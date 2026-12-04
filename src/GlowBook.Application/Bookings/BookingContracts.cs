using System.ComponentModel.DataAnnotations;
using GlowBook.Domain.Bookings;

namespace GlowBook.Application.Bookings;

public sealed record CreateBookingRequest(Guid OfferingId, DateTimeOffset StartUtc, [property: Required, MaxLength(100)] string IdempotencyKey, [property: MaxLength(500)] string? Notes);
public sealed record BookingActionRequest([property: MaxLength(500)] string? Reason, Guid ConcurrencyToken);
public sealed record RescheduleBookingRequest(DateTimeOffset StartUtc, Guid ConcurrencyToken);
public sealed record WaitlistRequest(Guid OfferingId, DateOnly FromDate, DateOnly ToDate);
public sealed record WaitlistDto(Guid Id, Guid OfferingId, string BusinessName, string ServiceName, string StaffName,
    DateOnly FromDate, DateOnly ToDate, DateTime ExpiresAtUtc, WaitlistStatus Status, DateTime? OfferedStartUtc, DateTime CreatedAtUtc);
public sealed record BookingDto(Guid Id, Guid CustomerUserId, Guid BusinessId, Guid StaffMemberId, Guid OfferingId,
    string StaffName, string BusinessName, string ServiceName, decimal Price, int DurationMinutes, DateTime StartUtc,
    DateTime EndUtc, BookingStatus Status, Guid ConcurrencyToken, string TimeZone, string CancellationPolicy);
public enum BookingTransitionResult { Success, Rejected, Stale, InvalidTransition }

public interface IBookingService
{
    Task<BookingDto?> CreateAsync(Guid customerId, CreateBookingRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<BookingDto>> CustomerBookingsAsync(Guid customerId, CancellationToken ct);
    Task<IReadOnlyCollection<BookingDto>> ProfessionalBookingsAsync(Guid ownerId, CancellationToken ct);
    Task<IReadOnlyCollection<BookingDto>> AdminBookingsAsync(CancellationToken ct);
    Task<BookingTransitionResult> TransitionAsync(Guid actorId, bool professional, Guid bookingId, BookingStatus target, BookingActionRequest request, CancellationToken ct);
    Task<BookingTransitionResult> RescheduleAsync(Guid customerId, Guid bookingId, RescheduleBookingRequest request, CancellationToken ct);
    Task<WaitlistDto?> JoinWaitlistAsync(Guid customerId, WaitlistRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<WaitlistDto>> CustomerWaitlistAsync(Guid customerId, CancellationToken ct);
    Task<bool> CancelWaitlistAsync(Guid customerId, Guid waitlistId, CancellationToken ct);
}
