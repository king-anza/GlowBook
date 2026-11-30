using System.ComponentModel.DataAnnotations;
using GlowBook.Domain.Commercial;

namespace GlowBook.Application.Commercial;

public sealed record PlanDto(CommercialPlan Plan, string Name, int PreviewMonthlyPrice, string Summary,
    IReadOnlyCollection<string> Features, bool Available, string Notice);
public sealed record PlanInterestDto(CommercialPlan Plan, DateTime UpdatedAtUtc);
public sealed record PlacementRequest(PlacementTargetType TargetType, Guid TargetId,
    [property: Required, MaxLength(50)] string Label, DateTime StartsAtUtc, DateTime EndsAtUtc,
    [property: Range(1, 10)] int Priority, [property: Range(0, 9999)] decimal PreviewMonthlyPrice);
public sealed record PlacementDto(Guid Id, PlacementTargetType TargetType, Guid TargetId, string TargetName,
    string Label, DateTime StartsAtUtc, DateTime EndsAtUtc, int Priority, decimal PreviewMonthlyPrice,
    PlacementStatus Status, bool IsCurrentlyFeatured);
public sealed record CommercialInsightsDto(IReadOnlyDictionary<CommercialPlan, int> PlanInterest,
    IReadOnlyDictionary<CommercialConcept, int> ConceptInterest, int FeaturedImpressions, int FeaturedClicks,
    decimal FeaturedClickThroughPercent, int AnalyticsPeriodDays);

public interface ICommercialService
{
    IReadOnlyCollection<PlanDto> Plans();
    Task<PlanInterestDto?> CurrentPlanInterestAsync(Guid ownerId, CancellationToken ct);
    Task<PlanInterestDto?> RecordPlanInterestAsync(Guid ownerId, CommercialPlan plan, CancellationToken ct);
    Task<IReadOnlyCollection<CommercialConcept>> ConceptInterestsAsync(Guid userId, CancellationToken ct);
    Task<bool> RecordConceptInterestAsync(Guid userId, CommercialConcept concept, CancellationToken ct);
    Task<IReadOnlyCollection<PlacementDto>> PlacementsAsync(CancellationToken ct);
    Task<PlacementDto?> CreatePlacementAsync(Guid adminId, PlacementRequest request, CancellationToken ct);
    Task<bool> SetPlacementStatusAsync(Guid adminId, Guid id, PlacementStatus status, CancellationToken ct);
    Task<CommercialInsightsDto> InsightsAsync(int periodDays, CancellationToken ct);
}
