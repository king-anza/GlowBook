using GlowBook.Domain.Catalogue;
using GlowBook.Domain.Professionals;

namespace GlowBook.Domain.Bookings;

public enum BookingStatus { Pending, Confirmed, Rejected, Cancelled, Completed, NoShow }

public sealed class Booking
{
    public Guid Id { get; set; }
    public Guid CustomerUserId { get; set; }
    public Guid BusinessId { get; set; }
    public Guid BusinessLocationId { get; set; }
    public Guid StaffMemberId { get; set; }
    public Guid ServiceOfferingId { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public string ServiceNameSnapshot { get; set; } = string.Empty;
    public decimal PriceSnapshot { get; set; }
    public int DurationMinutesSnapshot { get; set; }
    public string[] AddOnsSnapshot { get; set; } = [];
    public decimal AddOnsTotalSnapshot { get; set; }
    public decimal EstimatedTotalSnapshot { get; set; }
    public decimal DepositAmountSnapshot { get; set; }
    public string EstimatedExtrasSnapshot { get; set; } = string.Empty;
    public string? CustomerNotes { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ConfirmedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public Guid ConcurrencyToken { get; set; } = Guid.NewGuid();
    public Business Business { get; set; } = null!;
    public BusinessLocation BusinessLocation { get; set; } = null!;
    public StaffMember StaffMember { get; set; } = null!;
    public ServiceOffering ServiceOffering { get; set; } = null!;
    public ICollection<BookingStatusHistory> StatusHistory { get; set; } = [];
    public ICollection<BookingRescheduleHistory> RescheduleHistory { get; set; } = [];
}

public sealed class BookingStatusHistory
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public BookingStatus? PreviousStatus { get; set; }
    public BookingStatus NewStatus { get; set; }
    public Guid ActorUserId { get; set; }
    public string? Reason { get; set; }
    public DateTime ChangedAtUtc { get; set; }
    public Booking Booking { get; set; } = null!;
}

public sealed class BookingRescheduleHistory
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public DateTime PreviousStartUtc { get; set; }
    public DateTime PreviousEndUtc { get; set; }
    public DateTime NewStartUtc { get; set; }
    public DateTime NewEndUtc { get; set; }
    public Guid ActorUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; }
    public Booking Booking { get; set; } = null!;
}

public enum WaitlistStatus { Active, Notified, Cancelled, Expired }

public sealed class BookingWaitlistEntry
{
    public Guid Id { get; set; }
    public Guid CustomerUserId { get; set; }
    public Guid ServiceOfferingId { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public WaitlistStatus Status { get; set; } = WaitlistStatus.Active;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? NotifiedAtUtc { get; set; }
    public DateTime? OfferedStartUtc { get; set; }
    public ServiceOffering ServiceOffering { get; set; } = null!;
}
