using System.Data;
using System.Text;
using GlowBook.Application.Availability;
using GlowBook.Application.Bookings;
using GlowBook.Domain.Bookings;
using GlowBook.Domain.Professionals;
using GlowBook.Domain.Operations;
using GlowBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GlowBook.Infrastructure.Bookings;

internal sealed class BookingService(GlowBookDbContext db, IAvailabilityService availability, ILogger<BookingService> logger) : IBookingService
{
    private static readonly BookingStatus[] Occupying = [BookingStatus.Pending, BookingStatus.Confirmed];
    public async Task<BookingDto?> CreateAsync(Guid customerId, CreateBookingRequest request, CancellationToken ct)
    {
        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length == 0) return null;
        if (!await db.Users.AnyAsync(x => x.Id == customerId && x.EmailConfirmed && x.AccountStatus == "Active", ct)) return null;
        var existing = await Query().SingleOrDefaultAsync(x => x.CustomerUserId == customerId && x.IdempotencyKey == idempotencyKey, ct); if (existing is not null) return Map(existing);
        var offering = await db.ServiceOfferings.Include(x => x.Service).ThenInclude(x => x.Business).Include(x => x.StaffMember).Include(x => x.BusinessLocation).Include(x => x.AddOns).SingleOrDefaultAsync(x => x.Id == request.OfferingId && x.IsActive && x.Service.IsActive && x.StaffMember.IsActive && x.StaffMember.AcceptingBookings && x.BusinessLocation.IsActive && x.Service.Business.ApprovalStatus == BusinessApprovalStatus.Approved, ct); if (offering is null) return null;
        var requestedAddOnIds = (request.AddOnIds ?? []).Distinct().ToArray();
        var selectedAddOns = offering.AddOns.Where(x => requestedAddOnIds.Contains(x.Id)).OrderBy(x => x.DisplayOrder).ToArray();
        if (selectedAddOns.Length != requestedAddOnIds.Length) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({offering.StaffMemberId.ToString()}))", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({$"{customerId}:{idempotencyKey}"}))", ct);
        var start = request.StartUtc.UtcDateTime; var end = start.AddMinutes(offering.DurationMinutes + offering.BufferMinutes);
        existing = await Query().SingleOrDefaultAsync(x => x.CustomerUserId == customerId && x.IdempotencyKey == idempotencyKey, ct); if (existing is not null) return Map(existing);
        if (start <= DateTime.UtcNow) return null;
        if (await db.Bookings.AnyAsync(x => x.StaffMemberId == offering.StaffMemberId && Occupying.Contains(x.Status) && x.StartUtc < end && x.EndUtc > start, ct)) return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(offering.BusinessLocation.TimeZone); var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(start, zone));
        var slots = await availability.SlotsAsync(offering.StaffMemberId, offering.Id, localDate, localDate, ct); if (!slots.Any(x => x.StartUtc == start)) return null;
        var addOnTotal = selectedAddOns.Sum(x => x.Price);
        var booking = new Booking { Id = Guid.NewGuid(), CustomerUserId = customerId, BusinessId = offering.Service.BusinessId, BusinessLocationId = offering.BusinessLocationId, StaffMemberId = offering.StaffMemberId, ServiceOfferingId = offering.Id, StartUtc = start, EndUtc = end, ServiceNameSnapshot = offering.Service.Name, PriceSnapshot = offering.Price, DurationMinutesSnapshot = offering.DurationMinutes, AddOnsSnapshot = selectedAddOns.Select(x => $"{x.Name} — R{x.Price:0.00}").ToArray(), AddOnsTotalSnapshot = addOnTotal, EstimatedTotalSnapshot = offering.Price + addOnTotal, DepositAmountSnapshot = offering.DepositAmount, EstimatedExtrasSnapshot = offering.EstimatedExtras, CustomerNotes = request.Notes?.Trim(), IdempotencyKey = idempotencyKey, CreatedAtUtc = DateTime.UtcNow };
        booking.StatusHistory.Add(new BookingStatusHistory { Id = Guid.NewGuid(), NewStatus = BookingStatus.Pending, ActorUserId = customerId, ChangedAtUtc = DateTime.UtcNow });
        db.Bookings.Add(booking);
        db.Notifications.AddRange(Notification(customerId, "BookingCreated", booking.Id), Notification(offering.Service.Business.OwnerUserId, "BookingCreated", booking.Id, true));
        db.AuditLogs.Add(Audit(customerId, "BookingCreated", booking.Id, null));
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return Map(await Query().SingleAsync(x => x.Id == booking.Id, ct));
    }
    public async Task<IReadOnlyCollection<BookingDto>> CustomerBookingsAsync(Guid id, CancellationToken ct)
    {
        var bookings = await Query().Where(x => x.CustomerUserId == id).OrderByDescending(x => x.StartUtc).Take(500).ToArrayAsync(ct);
        var ids = bookings.Select(x => x.Id).ToArray();
        var reminderRows = await db.Notifications.AsNoTracking().Where(x => x.RecipientUserId == id && x.EventType == "BookingReminder" && ids.Contains(x.SubjectId))
            .Select(x => new { x.SubjectId, x.CreatedAtUtc }).ToArrayAsync(ct);
        var reminders = reminderRows.GroupBy(x => x.SubjectId).ToDictionary(x => x.Key, x => x.Select(n => n.CreatedAtUtc).ToArray());
        return bookings.Select(x => Map(x, reminders.GetValueOrDefault(x.Id, []))).ToArray();
    }
    public async Task<IReadOnlyCollection<BookingDto>> ProfessionalBookingsAsync(Guid id, CancellationToken ct) => (await Query().Where(x => x.Business.OwnerUserId == id || x.StaffMember.LinkedUserId == id).OrderByDescending(x => x.StartUtc).Take(500).ToArrayAsync(ct)).Select(x => Map(x)).ToArray();
    public async Task<IReadOnlyCollection<BookingDto>> AdminBookingsAsync(CancellationToken ct) => (await Query().OrderByDescending(x => x.StartUtc).Take(500).ToArrayAsync(ct)).Select(x => Map(x)).ToArray();
    public async Task<BookingTransitionResult> TransitionAsync(Guid actorId, bool professional, Guid id, BookingStatus target, BookingActionRequest request, CancellationToken ct)
    {
        var booking = await Query().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (booking is null) { logger.LogWarning("Booking transition rejected because the booking was not found."); return BookingTransitionResult.Rejected; }
        if (booking.ConcurrencyToken != request.ConcurrencyToken) { logger.LogInformation("Booking transition rejected because its version is stale."); return BookingTransitionResult.Stale; }
        if (professional ? booking.Business.OwnerUserId != actorId && booking.StaffMember.LinkedUserId != actorId : booking.CustomerUserId != actorId) { logger.LogWarning("Booking transition rejected because the actor does not own the resource."); return BookingTransitionResult.Rejected; }
        var allowed = professional ? AllowedProfessional(booking.Status, target) : target == BookingStatus.Cancelled && booking.Status is BookingStatus.Pending or BookingStatus.Confirmed;
        if (!allowed) { logger.LogInformation("Booking transition rejected because the requested status change is not allowed."); return BookingTransitionResult.InvalidTransition; }
        var previous = booking.Status; var changedAt = DateTime.UtcNow; var nextToken = Guid.NewGuid();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var updated = await db.Bookings.Where(x => x.Id == id && x.ConcurrencyToken == request.ConcurrencyToken && x.Status == previous).ExecuteUpdateAsync(setters => setters
            .SetProperty(x => x.Status, target)
            .SetProperty(x => x.ConcurrencyToken, nextToken)
            .SetProperty(x => x.ConfirmedAtUtc, x => target == BookingStatus.Confirmed ? changedAt : x.ConfirmedAtUtc)
            .SetProperty(x => x.CompletedAtUtc, x => target == BookingStatus.Completed ? changedAt : x.CompletedAtUtc), ct);
        if (updated != 1) { await transaction.RollbackAsync(ct); return BookingTransitionResult.Stale; }
        db.BookingStatusHistory.Add(new BookingStatusHistory { Id = Guid.NewGuid(), BookingId = booking.Id, PreviousStatus = previous, NewStatus = target, ActorUserId = actorId, Reason = request.Reason?.Trim(), ChangedAtUtc = changedAt });
        db.Notifications.Add(Notification(professional ? booking.CustomerUserId : booking.Business.OwnerUserId, $"Booking{target}", booking.Id, !professional));
        db.AuditLogs.Add(Audit(actorId, $"Booking{target}", booking.Id, request.Reason?.Trim()));
        if (target is BookingStatus.Cancelled or BookingStatus.Rejected) await NotifyNextWaitlistAsync(booking, booking.StartUtc, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return BookingTransitionResult.Success;
    }
    public async Task<BookingTransitionResult> RescheduleAsync(Guid customerId, Guid id, RescheduleBookingRequest request, CancellationToken ct)
    {
        var booking = await Query().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (booking is null || booking.CustomerUserId != customerId) return BookingTransitionResult.Rejected;
        if (booking.ConcurrencyToken != request.ConcurrencyToken) return BookingTransitionResult.Stale;
        if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed) || booking.StartUtc <= DateTime.UtcNow.AddHours(24)) return BookingTransitionResult.InvalidTransition;
        var start = request.StartUtc.UtcDateTime;
        if (start == booking.StartUtc) return BookingTransitionResult.InvalidTransition;
        var offering = await db.ServiceOfferings.AsNoTracking().SingleAsync(x => x.Id == booking.ServiceOfferingId, ct);
        var end = start.AddMinutes(booking.DurationMinutesSnapshot + offering.BufferMinutes);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({booking.StaffMemberId.ToString()}))", ct);
        if (await db.Bookings.AnyAsync(x => x.Id != id && x.StaffMemberId == booking.StaffMemberId && Occupying.Contains(x.Status) && x.StartUtc < end && x.EndUtc > start, ct)) return BookingTransitionResult.InvalidTransition;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(booking.BusinessLocation.TimeZone);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(start, zone));
        var slots = await availability.SlotsAsync(booking.StaffMemberId, booking.ServiceOfferingId, date, date, ct);
        if (!slots.Any(x => x.StartUtc == start)) return BookingTransitionResult.InvalidTransition;
        var previousStart = booking.StartUtc; var previousEnd = booking.EndUtc; var previousStatus = booking.Status; var now = DateTime.UtcNow;
        booking.StartUtc = start; booking.EndUtc = end; booking.Status = BookingStatus.Pending; booking.ConfirmedAtUtc = null; booking.ConcurrencyToken = Guid.NewGuid();
        db.BookingRescheduleHistory.Add(new() { Id = Guid.NewGuid(), BookingId = id, PreviousStartUtc = previousStart, PreviousEndUtc = previousEnd, NewStartUtc = start, NewEndUtc = end, ActorUserId = customerId, ChangedAtUtc = now });
        if (previousStatus == BookingStatus.Confirmed) db.BookingStatusHistory.Add(new() { Id = Guid.NewGuid(), BookingId = id, PreviousStatus = previousStatus, NewStatus = BookingStatus.Pending, ActorUserId = customerId, Reason = "Rescheduled; confirmation required", ChangedAtUtc = now });
        db.Notifications.Add(Notification(booking.Business.OwnerUserId, "BookingRescheduled", id, true));
        db.AuditLogs.Add(Audit(customerId, "BookingRescheduled", id, $"{previousStart:O} -> {start:O}"));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { await transaction.RollbackAsync(ct); return BookingTransitionResult.Stale; }
        await NotifyNextWaitlistAsync(booking, previousStart, ct);
        await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); return BookingTransitionResult.Success;
    }

    public async Task<WaitlistDto?> JoinWaitlistAsync(Guid customerId, WaitlistRequest request, CancellationToken ct)
    {
        var offering = await db.ServiceOfferings.Include(x => x.Service).ThenInclude(x => x.Business).Include(x => x.StaffMember).Include(x => x.BusinessLocation)
            .SingleOrDefaultAsync(x => x.Id == request.OfferingId && x.IsActive && x.Service.IsActive && x.StaffMember.IsActive && x.StaffMember.AcceptingBookings && x.BusinessLocation.IsActive && x.Service.Business.ApprovalStatus == BusinessApprovalStatus.Approved, ct);
        if (offering is null) return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(offering.BusinessLocation.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone));
        if (request.FromDate < today || request.ToDate < request.FromDate || request.ToDate.DayNumber - request.FromDate.DayNumber > 31 || request.ToDate > today.AddDays(90)
            || await db.BookingWaitlistEntries.AnyAsync(x => x.CustomerUserId == customerId && x.ServiceOfferingId == request.OfferingId && x.Status == WaitlistStatus.Active, ct)) return null;
        var expires = TimeZoneInfo.ConvertTimeToUtc(request.ToDate.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
        var item = new BookingWaitlistEntry { Id = Guid.NewGuid(), CustomerUserId = customerId, ServiceOfferingId = request.OfferingId, FromDate = request.FromDate, ToDate = request.ToDate, ExpiresAtUtc = expires, CreatedAtUtc = DateTime.UtcNow };
        db.BookingWaitlistEntries.Add(item); db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorUserId = customerId, Action = "BookingWaitlistJoined", SubjectType = "BookingWaitlist", SubjectId = item.Id, Details = $"{request.FromDate:O} to {request.ToDate:O}", OccurredAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct); item.ServiceOffering = offering; return MapWaitlist(item);
    }

    public async Task<IReadOnlyCollection<WaitlistDto>> CustomerWaitlistAsync(Guid customerId, CancellationToken ct)
    {
        await db.BookingWaitlistEntries.Where(x => x.CustomerUserId == customerId && x.Status == WaitlistStatus.Active && x.ExpiresAtUtc <= DateTime.UtcNow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, WaitlistStatus.Expired), ct);
        return (await WaitlistQuery().Where(x => x.CustomerUserId == customerId).OrderByDescending(x => x.CreatedAtUtc).Take(100).ToArrayAsync(ct)).Select(MapWaitlist).ToArray();
    }

    public async Task<bool> CancelWaitlistAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        var item = await db.BookingWaitlistEntries.SingleOrDefaultAsync(x => x.Id == id && x.CustomerUserId == customerId && x.Status == WaitlistStatus.Active, ct);
        if (item is null) return false;
        item.Status = WaitlistStatus.Cancelled;
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorUserId = customerId, Action = "BookingWaitlistCancelled", SubjectType = "BookingWaitlist", SubjectId = id, OccurredAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<string?> CalendarAsync(Guid customerId, Guid id, CancellationToken ct)
    {
        var booking = await Query().SingleOrDefaultAsync(x => x.Id == id && x.CustomerUserId == customerId && x.Status != BookingStatus.Cancelled && x.Status != BookingStatus.Rejected, ct);
        if (booking is null) return null;
        static string Escape(string value) => value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", string.Empty).Replace("\n", "\\n");
        var builder = new StringBuilder();
        builder.AppendLine("BEGIN:VCALENDAR").AppendLine("VERSION:2.0").AppendLine("PRODID:-//Glow by LunaMay//Appointments//EN")
            .AppendLine("CALSCALE:GREGORIAN").AppendLine($"X-WR-TIMEZONE:{booking.BusinessLocation.TimeZone}").AppendLine("BEGIN:VEVENT")
            .AppendLine($"UID:{booking.Id}@glowbylunamay.co.za").AppendLine($"DTSTAMP:{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}")
            .AppendLine($"DTSTART:{booking.StartUtc:yyyyMMdd'T'HHmmss'Z'}").AppendLine($"DTEND:{booking.EndUtc:yyyyMMdd'T'HHmmss'Z'}")
            .AppendLine($"SUMMARY:{Escape(booking.ServiceNameSnapshot + " at " + booking.Business.TradingName)}")
            .AppendLine($"DESCRIPTION:{Escape("Booking status: " + booking.Status + ". No payment is recorded by this calendar event.")}")
            .AppendLine("END:VEVENT").AppendLine("END:VCALENDAR");
        return builder.ToString();
    }

    private async Task NotifyNextWaitlistAsync(Booking booking, DateTime releasedStartUtc, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({$"waitlist:{booking.ServiceOfferingId}"}))", ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(booking.BusinessLocation.TimeZone);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(releasedStartUtc, zone));
        if (!(await availability.SlotsAsync(booking.StaffMemberId, booking.ServiceOfferingId, date, date, ct)).Any(x => x.StartUtc == releasedStartUtc)) return;
        await db.BookingWaitlistEntries.Where(x => x.Status == WaitlistStatus.Active && x.ExpiresAtUtc <= DateTime.UtcNow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Status, WaitlistStatus.Expired), ct);
        var next = await db.BookingWaitlistEntries.Where(x => x.ServiceOfferingId == booking.ServiceOfferingId && x.Status == WaitlistStatus.Active
                && x.FromDate <= date && x.ToDate >= date && x.CustomerUserId != booking.CustomerUserId)
            .OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (next is null) return;
        next.Status = WaitlistStatus.Notified; next.NotifiedAtUtc = DateTime.UtcNow; next.OfferedStartUtc = releasedStartUtc;
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), Action = "BookingWaitlistNotified", SubjectType = "BookingWaitlist", SubjectId = next.Id, Details = releasedStartUtc.ToString("O"), OccurredAtUtc = DateTime.UtcNow });
        db.Notifications.Add(new Notification { Id = Guid.NewGuid(), RecipientUserId = next.CustomerUserId, EventType = "WaitlistOpening",
            Title = "An appointment opened up", Message = "A matching time is available. It is not held, so book soon if it suits you.",
            ActionUrl = $"/book/{booking.StaffMemberId}/{booking.ServiceOfferingId}?waitlist={next.Id}", SubjectType = "BookingWaitlist", SubjectId = next.Id, CreatedAtUtc = DateTime.UtcNow });
    }
    private static bool AllowedProfessional(BookingStatus current, BookingStatus target) => (current, target) switch { (BookingStatus.Pending, BookingStatus.Confirmed or BookingStatus.Rejected or BookingStatus.Cancelled) => true, (BookingStatus.Confirmed, BookingStatus.Completed or BookingStatus.NoShow or BookingStatus.Cancelled) => true, _ => false };
    private IQueryable<Booking> Query() => db.Bookings.Include(x => x.Business).Include(x => x.BusinessLocation).Include(x => x.StaffMember).Include(x => x.StatusHistory).Include(x => x.RescheduleHistory);
    private IQueryable<BookingWaitlistEntry> WaitlistQuery() => db.BookingWaitlistEntries.Include(x => x.ServiceOffering).ThenInclude(x => x.Service).ThenInclude(x => x.Business).Include(x => x.ServiceOffering).ThenInclude(x => x.StaffMember);
    private static BookingDto Map(Booking x, IReadOnlyCollection<DateTime>? reminderTimes = null)
    {
        var statusItems = x.StatusHistory.OrderBy(h => h.ChangedAtUtc).Select(h => new BookingTimelineItemDto("Status", h.NewStatus == BookingStatus.Pending && h.PreviousStatus is null ? "Requested" : h.NewStatus.ToString(), h.ChangedAtUtc, h.Reason, h.NewStatus == x.Status)).ToList();
        statusItems.AddRange(x.RescheduleHistory.Select(h => new BookingTimelineItemDto("Rescheduled", "New time requested", h.ChangedAtUtc, $"Moved from {h.PreviousStartUtc:O}", false)));
        statusItems.AddRange((reminderTimes ?? []).Select(time => new BookingTimelineItemDto("Reminder", "Reminder sent", time, null, false)));
        return new(x.Id, x.CustomerUserId, x.BusinessId, x.StaffMemberId, x.ServiceOfferingId, x.StaffMember.DisplayName, x.Business.TradingName, x.ServiceNameSnapshot, x.PriceSnapshot, x.DurationMinutesSnapshot, x.StartUtc, x.EndUtc, x.Status, x.ConcurrencyToken, x.BusinessLocation.TimeZone, x.Business.CancellationPolicy, x.AddOnsSnapshot, x.AddOnsTotalSnapshot, x.EstimatedTotalSnapshot, x.DepositAmountSnapshot, x.EstimatedExtrasSnapshot, statusItems.OrderBy(h => h.OccurredAtUtc).ToArray());
    }
    private static WaitlistDto MapWaitlist(BookingWaitlistEntry x) => new(x.Id, x.ServiceOfferingId, x.ServiceOffering.Service.Business.TradingName, x.ServiceOffering.Service.Name, x.ServiceOffering.StaffMember.DisplayName, x.FromDate, x.ToDate, x.ExpiresAtUtc, x.Status, x.OfferedStartUtc, x.CreatedAtUtc);
    private static Notification Notification(Guid recipientId, string eventType, Guid bookingId, bool professionalRecipient = false)
    {
        var state = eventType.Replace("Booking", string.Empty);
        return new() { Id = Guid.NewGuid(), RecipientUserId = recipientId, EventType = eventType,
            Title = state == "Created" ? (professionalRecipient ? "New studio booking request" : "Your booking request was submitted") : $"Booking {state.ToLowerInvariant()}",
            Message = state == "Created" ? (professionalRecipient
                ? $"Your studio received a booking request. Open Studio > Booking requests using the account that owns this studio. Booking reference: {bookingId}."
                : $"Your appointment request is pending. Open My bookings to see its status. Booking reference: {bookingId}.") : $"A booking was {state.ToLowerInvariant()}.",
            ActionUrl = $"{(professionalRecipient ? "/professional/bookings" : "/bookings")}?booking={bookingId}", SubjectType = "Booking", SubjectId = bookingId, CreatedAtUtc = DateTime.UtcNow };
    }
    private static AuditLog Audit(Guid actorId, string action, Guid bookingId, string? details) => new() { Id = Guid.NewGuid(), ActorUserId = actorId, Action = action, SubjectType = "Booking", SubjectId = bookingId, Details = details, OccurredAtUtc = DateTime.UtcNow };
}
