using GlowBook.Application.Identity;
using GlowBook.Domain.Operations;
using GlowBook.Infrastructure.Persistence;
using GlowBook.Infrastructure.Professionals;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GlowBook.Infrastructure.Operations;

internal sealed class NotificationDispatcher(IServiceScopeFactory scopes, IEmailClient email, IPushNotificationSender push, IConfiguration configuration, ILogger<NotificationDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        do { await DispatchAsync(stoppingToken); } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DispatchAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
            var pending = await db.Notifications.Where(x => x.Status == NotificationStatus.Pending && x.AttemptCount < 5).OrderBy(x => x.CreatedAtUtc).Take(20).ToListAsync(ct);
            foreach (var item in pending)
            {
                if (item.EventType.StartsWith(StudioReviewDelivery.EventPrefix, StringComparison.Ordinal))
                {
                    await DispatchStudioReviewAsync(item.Id, ct);
                    continue;
                }

                var recipient = await db.Users.Where(x => x.Id == item.RecipientUserId).Select(x => x.Email).SingleOrDefaultAsync(ct);
                item.AttemptCount++;
                try
                {
                    var preference = await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == item.RecipientUserId, ct);
                    var hasPush = push.IsConfigured && await db.PushDevices.AnyAsync(x => x.UserId == item.RecipientUserId && x.RevokedAtUtc == null, ct);
                    if (hasPush && item.PushProcessedAtUtc is null) { item.AttemptCount--; continue; }
                    var shouldEmail = item.EventType == "BookingReminder"
                        ? preference?.ReminderEmail ?? true
                        : preference is null || preference.EmailFallback && (!hasPush || item.PushDeliveredAtUtc is null);
                    if (!shouldEmail || !string.IsNullOrWhiteSpace(recipient) && await email.SendAsync(recipient, item.Title, $"{item.Message}\n\nOpen Glow by LunaMay to view the details.\n\nFind it. Book it. Glow.", ct))
                    {
                        item.Status = NotificationStatus.Sent;
                        item.ProcessedAtUtc = DateTime.UtcNow;
                    }
                    else if (item.AttemptCount >= 5)
                    {
                        item.Status = NotificationStatus.Failed;
                        item.ProcessedAtUtc = DateTime.UtcNow;
                    }
                }
                catch (Exception exception) { logger.LogWarning(exception, "Notification {NotificationId} delivery attempt failed", item.Id); if (item.AttemptCount >= 5) item.Status = NotificationStatus.Failed; }
            }
            await db.SaveChangesAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception exception) { logger.LogError(exception, "Notification dispatch cycle failed"); }
    }

    internal async Task DispatchStudioReviewAsync(Guid notificationId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Re-read status after the lock; a separate dispatcher replica may have processed this item.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({notificationId.ToString()}))", ct);
        var item = await db.Notifications.SingleOrDefaultAsync(
            x => x.Id == notificationId && x.Status == NotificationStatus.Pending && x.AttemptCount < 5, ct);
        if (item is null) return;
        if (item.PushProcessedAtUtc is null && push.IsConfigured
            && await db.PushDevices.AnyAsync(x => x.UserId == item.RecipientUserId && x.RevokedAtUtc == null, ct)) return;

        var activeEmail = StudioReviewDelivery.EmailEnabled(configuration)
            ? await db.Users.Where(x => x.Id == item.RecipientUserId && x.EmailConfirmed && x.AccountStatus == "Active")
                .Select(x => x.Email).SingleOrDefaultAsync(ct)
            : null;
        var allowed = !string.IsNullOrWhiteSpace(activeEmail) && (item.EventType == StudioReviewDelivery.AdminEvent
            ? StudioReviewDelivery.ReviewerId(configuration) == item.RecipientUserId
                && await StudioReviewDelivery.IsVerifiedAdminAsync(db, item.RecipientUserId, ct)
            : item.PushDeliveredAtUtc is null
                && await db.Businesses.AnyAsync(x => x.Id == item.SubjectId && x.OwnerUserId == item.RecipientUserId, ct)
                && await db.NotificationPreferences.AllAsync(x => x.UserId != item.RecipientUserId || x.EmailFallback, ct));
        if (!allowed)
            item.Status = NotificationStatus.Sent;
        else
        {
            item.AttemptCount++;
            try
            {
                // These notices contain fixed copy, never a login link, public contact, or a review reason.
                if (await email.SendAsync(activeEmail!, item.Title, item.Message, ct))
                    item.Status = NotificationStatus.Sent;
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                // Provider exception bodies may include recipient details.
                logger.LogWarning("Studio review notification {NotificationId} delivery attempt failed ({Type})",
                    item.Id, exception.GetType().Name);
            }
            if (item.Status == NotificationStatus.Pending && item.AttemptCount >= 5)
                item.Status = NotificationStatus.Failed;
        }
        if (item.Status != NotificationStatus.Pending) item.ProcessedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
