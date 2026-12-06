using GlowBook.Domain.Bookings;
using GlowBook.Domain.Professionals;

namespace GlowBook.Domain.Reviews;

public enum ReviewModerationStatus { Active, Hidden }

public sealed class Review
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid CustomerUserId { get; set; }
    public Guid BusinessId { get; set; }
    public int Rating { get; set; }
    public int? ResultRating { get; set; }
    public int? ProfessionalismRating { get; set; }
    public int? PunctualityRating { get; set; }
    public int? CleanlinessRating { get; set; }
    public int? ValueRating { get; set; }
    public int? CommunicationRating { get; set; }
    public int? PhotoAccuracyRating { get; set; }
    public bool? WouldBookAgain { get; set; }
    public string? Comment { get; set; }
    public ReviewModerationStatus ModerationStatus { get; set; } = ReviewModerationStatus.Active;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid ConcurrencyToken { get; set; } = Guid.NewGuid();
    public Booking Booking { get; set; } = null!;
    public Business Business { get; set; } = null!;
}
