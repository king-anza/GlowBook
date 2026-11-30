using System.Text.Json.Serialization;

namespace GlowBook.Domain.Commercial;

[JsonConverter(typeof(JsonStringEnumConverter<PlacementTargetType>))]
public enum PlacementTargetType { Business, WorkspaceOpportunity }
[JsonConverter(typeof(JsonStringEnumConverter<PlacementStatus>))]
public enum PlacementStatus { Active, Paused }
[JsonConverter(typeof(JsonStringEnumConverter<CommercialPlan>))]
public enum CommercialPlan { Free, Growth, Pro }
[JsonConverter(typeof(JsonStringEnumConverter<CommercialConcept>))]
public enum CommercialConcept { Loyalty, Referral, Voucher }

public sealed class FeaturedPlacement
{
    public Guid Id { get; set; }
    public PlacementTargetType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public string Label { get; set; } = string.Empty;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public int Priority { get; set; }
    public decimal PreviewMonthlyPrice { get; set; }
    public PlacementStatus Status { get; set; } = PlacementStatus.Active;
    public Guid CreatedByAdminUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class PlanInterest
{
    public Guid BusinessId { get; set; }
    public CommercialPlan Plan { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class ConceptInterest
{
    public Guid UserId { get; set; }
    public CommercialConcept Concept { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
