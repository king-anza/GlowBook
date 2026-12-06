using System.ComponentModel.DataAnnotations;

namespace GlowBook.Application.Reviews;

public sealed record ReviewRequest(
    [property: Range(1, 5)] int Rating,
    [property: MaxLength(1000)] string? Comment,
    Guid? ConcurrencyToken = null,
    [property: Range(1, 5)] int? ResultRating = null,
    [property: Range(1, 5)] int? ProfessionalismRating = null,
    [property: Range(1, 5)] int? PunctualityRating = null,
    [property: Range(1, 5)] int? CleanlinessRating = null,
    [property: Range(1, 5)] int? ValueRating = null,
    [property: Range(1, 5)] int? CommunicationRating = null,
    [property: Range(1, 5)] int? PhotoAccuracyRating = null,
    bool? WouldBookAgain = null);

public sealed record ReviewBreakdownDto(int? Result, int? Professionalism, int? Punctuality, int? Cleanliness, int? Value, int? Communication, int? PhotoAccuracy);
public sealed record ReviewDto(Guid Id, Guid BookingId, Guid BusinessId, int Rating, string? Comment, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, Guid ConcurrencyToken,
    ReviewBreakdownDto Breakdown, bool? WouldBookAgain);
public sealed record BusinessReviewsDto(double AverageRating, int ReviewCount, IReadOnlyCollection<ReviewDto> Reviews);
public sealed record AdminReviewDto(Guid Id, string BusinessName, int Rating, string? Comment, string Status, DateTime CreatedAtUtc);

public interface IReviewService
{
    Task<ReviewDto?> CreateAsync(Guid customerId, Guid bookingId, ReviewRequest request, CancellationToken ct);
    Task<ReviewDto?> UpdateAsync(Guid customerId, Guid reviewId, ReviewRequest request, CancellationToken ct);
    Task<bool> DeleteAsync(Guid customerId, Guid reviewId, CancellationToken ct);
    Task<IReadOnlyCollection<ReviewDto>> ForCustomerAsync(Guid customerId, CancellationToken ct);
    Task<BusinessReviewsDto> ForBusinessAsync(Guid businessId, int page, int pageSize, CancellationToken ct);
    Task<bool> SetHiddenAsync(Guid actorId, Guid reviewId, bool hidden, CancellationToken ct);
    Task<IReadOnlyCollection<AdminReviewDto>> ForModerationAsync(CancellationToken ct);
}
