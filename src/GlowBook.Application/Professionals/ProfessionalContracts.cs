using System.ComponentModel.DataAnnotations;
using GlowBook.Domain.Professionals;

namespace GlowBook.Application.Professionals;

public sealed record LocationRequest([property: MaxLength(150)] string AddressLine1, [property: MaxLength(150)] string? AddressLine2, [property: MaxLength(100)] string Suburb, [property: MaxLength(100)] string City, [property: RegularExpression("^(Eastern Cape|Free State|Gauteng|KwaZulu-Natal|Limpopo|Mpumalanga|North West|Northern Cape|Western Cape)$", ErrorMessage = "Choose a South African province.")] string Province, [property: RegularExpression("^[0-9]{4}$", ErrorMessage = "Enter a four-digit postal code.")] string PostalCode, [property: Range(-90, 90)] double? Latitude = null, [property: Range(-180, 180)] double? Longitude = null);
public sealed record BusinessRequest([property: MaxLength(150)] string TradingName, [property: MaxLength(2000)] string Description, [property: MaxLength(2000)] string CancellationPolicy, [property: EmailAddress, MaxLength(256)] string? PublicEmail, [property: Phone, MaxLength(30)] string? PublicPhone, [property: Required] LocationRequest Location, Guid? ConcurrencyToken);
public sealed record StaffRequest([property: Required, MaxLength(100)] string DisplayName, [property: MaxLength(1000)] string Biography, [property: MaxLength(100)] string? WorkspaceName = null, bool AcceptingBookings = true);
public sealed record ReviewRequest([property: MaxLength(1000)] string? Reason);
public sealed record BusinessDto(Guid Id, string TradingName, string Description, string CancellationPolicy, string? PublicEmail, string? PublicPhone, bool IsDemo, BusinessApprovalStatus Status, string? ReviewReason, Guid ConcurrencyToken, LocationRequest Location, IReadOnlyCollection<StaffDto> Staff);
public sealed record StaffDto(Guid Id, string DisplayName, string Biography, string? WorkspaceName, bool IsActive, bool AcceptingBookings);
public sealed record PortfolioImageRequest([property: Required, MaxLength(2048), Url, RegularExpression("^https://.*", ErrorMessage = "Image URL must use HTTPS.")] string ImageUrl, [property: Required, MaxLength(200)] string AltText, [property: Range(0, 9)] int DisplayOrder, [property: Range(typeof(bool), "true", "true", ErrorMessage = "Confirm that everyone shown consented to publication.")] bool ConsentConfirmed, Guid? StaffMemberId = null, [property: MaxLength(8)] string[]? Tags = null);
public sealed record PortfolioImageUploadRequest(
    [property: Required, MinLength(12), MaxLength(5 * 1024 * 1024)] byte[] Content,
    [property: Required, MaxLength(200)] string AltText,
    [property: Range(0, 9)] int DisplayOrder,
    [property: Range(typeof(bool), "true", "true", ErrorMessage = "Confirm that everyone shown consented to publication.")] bool ConsentConfirmed,
    Guid? StaffMemberId,
    [property: MaxLength(8)] string[]? Tags);
public sealed record PortfolioImageFileDto(byte[] Content, string ContentType);
public sealed record PortfolioImageDto(Guid Id, string ImageUrl, string AltText, int DisplayOrder, PortfolioImageStatus Status, bool ConsentConfirmed, Guid? StaffMemberId = null, IReadOnlyCollection<string>? Tags = null);
public sealed record AdminPortfolioImageDto(Guid Id, string BusinessName, string ImageUrl, string AltText, PortfolioImageStatus Status, bool ConsentConfirmed, DateTime CreatedAtUtc);
public sealed record ProfessionalOnboardingDto(
    bool AccountVerified,
    bool BusinessComplete,
    bool LocationComplete,
    bool PortfolioComplete,
    bool StaffComplete,
    bool ServicesComplete,
    bool PricingComplete,
    bool AvailabilityComplete,
    bool ApprovalSubmitted,
    string ApprovalStatus,
    string? ReviewReason);
public sealed record ProfessionalDashboardBookingDto(Guid Id, string CustomerName, string StaffName, string ServiceName,
    DateTime StartUtc, DateTime EndUtc, string Status);
public sealed record ProfessionalDashboardDto(
    string ApprovalStatus,
    string? ReviewReason,
    int SetupCompletedCount,
    int SetupTotalCount,
    int TodayBookingCount,
    int PendingBookingCount,
    int ActiveStaffCount,
    int StaffScheduledTodayCount,
    int PublishedSpaceCount,
    int PendingSpaceApplicationCount,
    IReadOnlyCollection<ProfessionalDashboardBookingDto> TodayBookings,
    string? StudioName = null);
public sealed record ProfessionalInsightPointDto(DateOnly Date, int BookingCount, int CompletedCount, int CancelledCount, int NoShowCount);
public sealed record ProfessionalInsightsDto(
    int PeriodDays,
    DateOnly From,
    DateOnly To,
    int BookingVolume,
    int CompletedCount,
    int CancellationCount,
    int NoShowCount,
    int? RepeatCustomerCount,
    bool CustomerPrivacyThresholdMet,
    int CapacityMinutes,
    int BookedMinutes,
    decimal ChairUtilisationPercent,
    IReadOnlyCollection<ProfessionalInsightPointDto> Daily);

public enum BusinessReviewResult { Success, NotFound, Conflict }

public interface IProfessionalService
{
    Task<BusinessDto?> GetAsync(Guid ownerId, CancellationToken ct);
    Task<ProfessionalOnboardingDto> OnboardingAsync(Guid ownerId, CancellationToken ct);
    Task<ProfessionalDashboardDto> DashboardAsync(Guid ownerId, CancellationToken ct);
    Task<ProfessionalInsightsDto> InsightsAsync(Guid ownerId, int periodDays, CancellationToken ct);
    Task<BusinessDto> SaveAsync(Guid ownerId, string ownerName, BusinessRequest request, CancellationToken ct);
    Task<bool> SubmitAsync(Guid ownerId, CancellationToken ct);
    Task<StaffDto?> AddStaffAsync(Guid ownerId, StaffRequest request, CancellationToken ct);
    Task<StaffDto?> UpdateStaffAsync(Guid ownerId, Guid staffId, StaffRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<BusinessDto>> PendingAsync(CancellationToken ct);
    Task<IReadOnlyCollection<BusinessDto>> ManagedAsync(CancellationToken ct);
    Task<BusinessReviewResult> ReviewAsync(Guid actorId, Guid businessId, BusinessApprovalStatus expectedStatus, BusinessApprovalStatus status, string? reason, CancellationToken ct);
    Task<bool> SetDemoAsync(Guid actorId, Guid businessId, bool isDemo, CancellationToken ct);
    Task<PortfolioImageDto?> UploadPortfolioImageAsync(Guid ownerId, PortfolioImageUploadRequest request, string contentType, CancellationToken ct);
    Task<PortfolioImageFileDto?> GetPortfolioImageFileAsync(Guid imageId, Guid? viewerId, bool isAdmin, CancellationToken ct);
    Task<PortfolioImageDto?> AddPortfolioImageAsync(Guid ownerId, PortfolioImageRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<PortfolioImageDto>> PortfolioImagesAsync(Guid ownerId, CancellationToken ct);
    Task<bool> DeletePortfolioImageAsync(Guid ownerId, Guid imageId, CancellationToken ct);
    Task<bool> ConfirmPortfolioImageConsentAsync(Guid ownerId, Guid imageId, CancellationToken ct);
    Task<bool> ModeratePortfolioImageAsync(Guid actorId, Guid imageId, bool hidden, CancellationToken ct);
    Task<IReadOnlyCollection<AdminPortfolioImageDto>> PortfolioModerationAsync(CancellationToken ct);
}
