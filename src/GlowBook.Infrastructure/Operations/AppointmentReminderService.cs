using GlowBook.Domain.Bookings;
using GlowBook.Domain.Operations;
using GlowBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GlowBook.Infrastructure.Operations;

internal sealed class AppointmentReminderService(IServiceScopeFactory scopes, ILogger<AppointmentReminderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        do { await CreateRemindersAsync(stoppingToken); } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
    private async Task CreateRemindersAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
            var now = DateTime.UtcNow;
            var bookings = await db.Bookings.AsNoTracking().Where(x => x.Status == BookingStatus.Confirmed && x.StartUtc >= now.AddHours(1.75) && x.StartUtc <= now.AddHours(48.25) &&
                !db.Notifications.Any(n => n.EventType == "BookingReminder" && n.SubjectId == x.Id && n.RecipientUserId == x.CustomerUserId))
                .Select(x => new { x.Id, x.CustomerUserId, x.ServiceNameSnapshot, x.StartUtc }).Take(300).ToArrayAsync(ct);
            var userIds = bookings.Select(x => x.CustomerUserId).Distinct().ToArray();
            var preferences = await db.NotificationPreferences.AsNoTracking().Where(x => userIds.Contains(x.UserId)).ToDictionaryAsync(x => x.UserId, ct);
            var due = bookings.Where(x => { var hours = preferences.GetValueOrDefault(x.CustomerUserId)?.ReminderHoursBefore ?? 24; return x.StartUtc >= now.AddHours(hours - 0.25) && x.StartUtc <= now.AddHours(hours + 0.25); }).Take(100).ToArray();
            foreach (var booking in due) { var hours = preferences.GetValueOrDefault(booking.CustomerUserId)?.ReminderHoursBefore ?? 24; db.Notifications.Add(new Notification { Id = Guid.NewGuid(), RecipientUserId = booking.CustomerUserId,
                EventType = "BookingReminder", Title = "Appointment reminder", Message = $"Your {booking.ServiceNameSnapshot} appointment is coming up in about {hours} hours.",
                ActionUrl = $"/bookings?booking={booking.Id}", SubjectType = "Booking", SubjectId = booking.Id, CreatedAtUtc = DateTime.UtcNow });
            }
            if (due.Length > 0) await db.SaveChangesAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception exception) { logger.LogError(exception, "Appointment reminder generation failed"); }
    }
}
