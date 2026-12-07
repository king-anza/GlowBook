using System.ComponentModel.DataAnnotations;
using GlowBook.Domain.Operations;

namespace GlowBook.Application.Operations;

public sealed record AdminUserDto(Guid Id, string Email, string DisplayName, string AccountStatus, DateTime CreatedAtUtc);
public sealed record AuditLogDto(Guid Id, Guid? ActorUserId, string Action, string SubjectType, Guid SubjectId, string? Details, DateTime OccurredAtUtc);
public sealed record SafetyCaseRequest(
    [property: Required, RegularExpression("^(Business|Booking|PortfolioImage|WorkspaceOpportunity|Review)$")] string SubjectType,
    Guid SubjectId,
    SafetyCaseCategory Category,
    [property: Required, MinLength(20), MaxLength(1500)] string Details);
public sealed record SafetyCaseDecisionRequest(SafetyCaseStatus Status, SafetyResolution Resolution,
    [property: Required, MinLength(10), MaxLength(1000)] string Reason);
public sealed record SafetyCaseDto(Guid Id, string SubjectType, Guid SubjectId, string SubjectLabel,
    SafetyCaseCategory Category, SafetyCaseStatus Status, SafetyCasePriority Priority, SafetyResolution Resolution,
    string Details, string? DecisionReason, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
public sealed record ExperienceEventRequest(
    [property: Required, RegularExpression("^(SearchPerformed|SearchSucceeded|SearchNoResults|SearchAbandoned|BookingStarted|BookingCompleted|OnboardingCompleted|FeaturedPlacementImpression|FeaturedPlacementClick|PlanComparisonViewed)$")] string EventType,
    [property: Range(0, 10_000)] int Value = 0);
public sealed record ExperienceAnalyticsPointDto(DateOnly Date, int Searches, int SuccessfulSearches, int BookingCompletions);
public sealed record ExperienceAnalyticsDto(int PeriodDays, int Searches, int SuccessfulSearches, decimal SearchSuccessPercent,
    int SearchAbandonments, int BookingStarts, int BookingCompletions, decimal BookingConversionPercent,
    int RepeatCustomers, int OnboardingCompletions, int RetentionDays, IReadOnlyCollection<ExperienceAnalyticsPointDto> Daily);
public sealed record ProductSuggestionRequest(ProductFeedbackCategory Category,
    [property: Required, MinLength(20), MaxLength(1500)] string Details, bool Anonymous);
public sealed record SearchGapRequest(ProductFeedbackCategory Category,
    [property: Required, MinLength(10), MaxLength(1000)] string Details,
    [property: MaxLength(150)] string? SearchTerm, [property: MaxLength(100)] string? City,
    [property: Range(0, 999999.99)] decimal? MinimumPrice, [property: Range(0, 999999.99)] decimal? MaximumPrice);
public sealed record ProviderFeedbackRequest(ProductFeedbackCategory Category,
    [property: Required, MinLength(20), MaxLength(1500)] string Details);
public sealed record PostBookingSurveyRequest(
    [property: Range(1, 2)] int Variant,
    SurveyDiscoverySource? DiscoverySource,
    SurveyPriceExperience? PriceExperience,
    SurveyProviderChoiceReason? ProviderChoiceReason,
    SurveyBookingHesitation? BookingHesitation,
    [property: MaxLength(150)] string? NextDesiredService);
public sealed record PostBookingSurveyDto(Guid BookingId, int Variant, bool Submitted,
    SurveyDiscoverySource? DiscoverySource, SurveyPriceExperience? PriceExperience, SurveyProviderChoiceReason? ProviderChoiceReason,
    SurveyBookingHesitation? BookingHesitation, string? NextDesiredService, DateTime? SubmittedAtUtc);
public sealed record ProductFeedbackDecisionRequest(ProductFeedbackStatus Status, [property: MaxLength(1000)] string? Note,
    bool IsPublic = false, [property: MaxLength(120)] string? PublicTitle = null, [property: MaxLength(500)] string? PublicSummary = null);
public sealed record ProductFeedbackDto(Guid Id, ProductFeedbackKind Kind, ProductFeedbackCategory Category,
    ProductFeedbackStatus Status, bool IsAnonymous, string Details, string? SearchTerm, string? City,
    decimal? MinimumPrice, decimal? MaximumPrice, string? ReporterDisplayName, Guid? BusinessId, string? BusinessName, string? AdminNote,
    bool IsPublic, string? PublicTitle, string? PublicSummary, int VoteCount, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
public sealed record ProductProposalDto(Guid Id, ProductFeedbackCategory Category, ProductFeedbackStatus Status,
    string Title, string Summary, int VoteCount, bool HasVoted, DateTime UpdatedAtUtc);
public sealed record CustomerInsightBreakdownDto(string Label, int Count);
public sealed record CustomerInsightsDto(int PeriodDays, decimal AverageRating, int RatingCount, int Suggestions,
    int UnsuccessfulSearches, int Saves, int SearchAbandonments, int Cancellations, int RepeatCustomers,
    IReadOnlyCollection<CustomerInsightBreakdownDto> RatingDimensions,
    IReadOnlyCollection<CustomerInsightBreakdownDto> SuggestionCategories,
    IReadOnlyCollection<CustomerInsightBreakdownDto> Regions,
    IReadOnlyCollection<CustomerInsightBreakdownDto> SeasonalPatterns);
public sealed record InsightBacklogRequest(Guid? SourceFeedbackId,
    [property: Required, MinLength(5), MaxLength(150)] string Title,
    [property: Required, MinLength(20), MaxLength(2000)] string Evidence,
    [property: Range(1, 1_000_000)] int Frequency,
    [property: Required, MinLength(3), MaxLength(200)] string AffectedSegment,
    [property: Required, MinLength(10), MaxLength(1000)] string BusinessValue,
    [property: Required, RegularExpression("^(Small|Medium|Large|Unknown)$")] string Effort,
    [property: Required, MinLength(20), MaxLength(1500)] string PrivacySafetyAssessment);
public sealed record InsightBacklogItemDto(Guid Id, Guid? SourceFeedbackId, string Title, string Evidence, int Frequency,
    string AffectedSegment, string BusinessValue, string Effort, string PrivacySafetyAssessment, DateTime CreatedAtUtc);

public interface IOperationsService
{
    Task<IReadOnlyCollection<AdminUserDto>> UsersAsync(int page, int pageSize, CancellationToken ct);
    Task<IReadOnlyCollection<AuditLogDto>> AuditAsync(int page, int pageSize, CancellationToken ct);
    Task<SafetyCaseDto?> CreateSafetyCaseAsync(Guid reporterId, SafetyCaseRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<SafetyCaseDto>> OwnSafetyCasesAsync(Guid reporterId, CancellationToken ct);
    Task<bool> BlockBusinessAsync(Guid userId, Guid businessId, CancellationToken ct);
    Task<bool> UnblockBusinessAsync(Guid userId, Guid businessId, CancellationToken ct);
    Task<IReadOnlyCollection<Guid>> BlockedBusinessesAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyCollection<SafetyCaseDto>> SafetyCasesAsync(string? search, string? status, CancellationToken ct);
    Task<bool> ReviewSafetyCaseAsync(Guid actorId, Guid caseId, SafetyCaseDecisionRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<AuditLogDto>> EntityHistoryAsync(string subjectType, Guid subjectId, CancellationToken ct);
    Task RecordExperienceAsync(ExperienceEventRequest request, CancellationToken ct);
    Task<ExperienceAnalyticsDto> ExperienceAnalyticsAsync(int periodDays, CancellationToken ct);
    Task<ProductFeedbackDto?> CreateSuggestionAsync(Guid reporterId, ProductSuggestionRequest request, CancellationToken ct);
    Task<ProductFeedbackDto?> CreateSearchGapAsync(Guid? reporterId, SearchGapRequest request, CancellationToken ct);
    Task<ProductFeedbackDto?> CreateProviderSuggestionAsync(Guid reporterId, ProviderFeedbackRequest request, CancellationToken ct);
    Task<ProductFeedbackDto?> CreateProviderTrendAsync(Guid reporterId, ProviderFeedbackRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<PostBookingSurveyDto>> PostBookingSurveysAsync(Guid customerId, CancellationToken ct);
    Task<PostBookingSurveyDto?> CreatePostBookingSurveyAsync(Guid customerId, Guid bookingId, PostBookingSurveyRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<ProductFeedbackDto>> ProductFeedbackAsync(string? status, CancellationToken ct);
    Task<bool> ReviewProductFeedbackAsync(Guid actorId, Guid id, ProductFeedbackDecisionRequest request, CancellationToken ct);
    Task<IReadOnlyCollection<ProductProposalDto>> ProductProposalsAsync(Guid? userId, CancellationToken ct);
    Task<bool> SetProductProposalVoteAsync(Guid userId, Guid id, bool vote, CancellationToken ct);
    Task<CustomerInsightsDto> CustomerInsightsAsync(int periodDays, CancellationToken ct);
    Task<IReadOnlyCollection<InsightBacklogItemDto>> InsightBacklogAsync(CancellationToken ct);
    Task<InsightBacklogItemDto?> CreateInsightBacklogAsync(Guid actorId, InsightBacklogRequest request, CancellationToken ct);
}
