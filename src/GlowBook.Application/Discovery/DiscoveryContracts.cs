namespace GlowBook.Application.Discovery;

public sealed record DiscoveryQuery(string? Search, Guid? CategoryId, string? Province, string? City, string? Suburb, decimal? MinPrice, decimal? MaxPrice, double? Latitude, double? Longitude, double? RadiusKm, string? Sort = null, int Page = 1, int PageSize = 20);
public sealed record BusinessSummaryDto(Guid Id, string TradingName, string Description, string City, string Suburb, string Province, bool IsDemo, string? CoverImageUrl, decimal FromPrice, IReadOnlyCollection<string> Categories, decimal AverageRating, int ReviewCount, DateOnly? NextAvailableDate, double? DistanceKm, bool IsFeatured = false, string? FeaturedLabel = null, DateTime? FeaturedUntilUtc = null, double? Latitude = null, double? Longitude = null);
public sealed record DiscoveryCollectionDto(string Slug, string Title, string Description, string SelectionRule, IReadOnlyCollection<BusinessSummaryDto> Items);
public sealed record CuratedCollectionRequest([property: System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(80)] string Title,
    [property: System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(240)] string Description,
    DateTime StartsAtUtc, DateTime EndsAtUtc, [property: System.ComponentModel.DataAnnotations.MinLength(1), System.ComponentModel.DataAnnotations.MaxLength(12)] Guid[] BusinessIds);
public sealed record CuratedCollectionDto(Guid Id, string Title, string Description, string Slug, DateTime StartsAtUtc, DateTime EndsAtUtc, bool IsActive, IReadOnlyCollection<Guid> BusinessIds);
public sealed record PublicOfferingDto(Guid Id, Guid StaffId, string StaffName, decimal Price, int DurationMinutes, int BufferMinutes);
public sealed record PublicServiceDto(Guid Id, string Category, string Name, string Description, IReadOnlyCollection<PublicOfferingDto> Offerings);
public sealed record PublicPortfolioImageDto(Guid Id, string ImageUrl, string AltText, Guid? StaffMemberId, IReadOnlyCollection<string> Tags);
public sealed record PublicStaffDto(Guid Id, string DisplayName, string Biography, IReadOnlyCollection<string> Specialities, DateTime? NextAvailableAtUtc, string VerificationLabel, IReadOnlyCollection<PublicPortfolioImageDto> PortfolioImages);
public sealed record PublicTrustDto(bool BusinessApproved, bool OwnerEmailVerified, bool IsDemo, DateTime? ApprovedAtUtc, string Explanation);
public sealed record PublicOpeningHoursDto(string Day, string OpensAt, string ClosesAt);
public sealed record BusinessDetailDto(Guid Id, string TradingName, string Description, string CancellationPolicy, string? PublicEmail, string? PublicPhone, bool IsDemo, string AddressLine1, string? AddressLine2, string Suburb, string City, string Province, string PostalCode, IReadOnlyCollection<PublicServiceDto> Services, IReadOnlyCollection<PublicPortfolioImageDto> PortfolioImages, IReadOnlyCollection<PublicStaffDto> Staff, IReadOnlyCollection<PublicOpeningHoursDto> OpeningHours, PublicTrustDto Trust);
public sealed record PagedResult<T>(IReadOnlyCollection<T> Items, int Page, int PageSize, int TotalCount);

public interface IDiscoveryService
{
    Task<PagedResult<BusinessSummaryDto>> SearchAsync(DiscoveryQuery query, CancellationToken ct);
    Task<BusinessDetailDto?> DetailAsync(Guid businessId, CancellationToken ct);
    Task<IReadOnlyCollection<Guid>> SavedIdsAsync(Guid userId, CancellationToken ct);
    Task<bool> SaveAsync(Guid userId, Guid businessId, CancellationToken ct);
    Task<bool> UnsaveAsync(Guid userId, Guid businessId, CancellationToken ct);
    Task<IReadOnlyCollection<BusinessSummaryDto>> RecentlyViewedAsync(Guid userId, CancellationToken ct);
    Task<bool> RecordViewAsync(Guid userId, Guid businessId, CancellationToken ct);
    Task ClearRecentlyViewedAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyCollection<DiscoveryCollectionDto>> CollectionsAsync(double? latitude, double? longitude, CancellationToken ct);
    Task<IReadOnlyCollection<CuratedCollectionDto>> CuratedCollectionsAsync(CancellationToken ct);
    Task<CuratedCollectionDto?> CreateCuratedCollectionAsync(Guid adminId, CuratedCollectionRequest request, CancellationToken ct);
    Task<bool> SetCuratedCollectionActiveAsync(Guid adminId, Guid id, bool active, CancellationToken ct);
}
