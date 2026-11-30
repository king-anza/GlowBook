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
}
