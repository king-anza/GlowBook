using GlowBook.Application.Commercial;
using GlowBook.Domain.Commercial;
using GlowBook.Domain.Operations;
using GlowBook.Domain.Professionals;
using GlowBook.Domain.Spaces;
using GlowBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GlowBook.Infrastructure.Commercial;

internal sealed class CommercialService(GlowBookDbContext db) : ICommercialService
{
    public IReadOnlyCollection<PlanDto> Plans() =>
    [
        new(CommercialPlan.Free, "Free", 0, "Run your core Glow workspace.", ["Business profile", "Bookings and calendar", "Basic insights"], true, "Available now. No card required."),
        new(CommercialPlan.Growth, "Growth", 149, "Explore tools for a growing client base.", ["Everything in Free", "Expanded insights", "Promotion previews"], false, "Preview only. Registering interest creates no charge or entitlement."),
        new(CommercialPlan.Pro, "Pro", 299, "Explore advanced multi-person operations.", ["Everything in Growth", "Team performance views", "Priority support concept"], false, "Preview only. Registering interest creates no charge or entitlement.")
    ];

    public async Task<PlanInterestDto?> CurrentPlanInterestAsync(Guid ownerId, CancellationToken ct) =>
        await (from interest in db.PlanInterests.AsNoTracking()
               join business in db.Businesses.AsNoTracking() on interest.BusinessId equals business.Id
               where business.OwnerUserId == ownerId
               select new PlanInterestDto(interest.Plan, interest.UpdatedAtUtc)).SingleOrDefaultAsync(ct);

    public async Task<PlanInterestDto?> RecordPlanInterestAsync(Guid ownerId, CommercialPlan plan, CancellationToken ct)
    {
        if (plan == CommercialPlan.Free) return null;
        var businessId = await db.Businesses.Where(x => x.OwnerUserId == ownerId).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (!businessId.HasValue) return null;
        var interest = await db.PlanInterests.SingleOrDefaultAsync(x => x.BusinessId == businessId, ct);
        if (interest is null) db.PlanInterests.Add(interest = new PlanInterest { BusinessId = businessId.Value });
        interest.Plan = plan;
        interest.UpdatedAtUtc = DateTime.UtcNow;
        Audit(ownerId, "PlanInterestRecorded", "Business", businessId.Value, plan.ToString());
        await db.SaveChangesAsync(ct);
        return new(interest.Plan, interest.UpdatedAtUtc);
    }

    public async Task<IReadOnlyCollection<CommercialConcept>> ConceptInterestsAsync(Guid userId, CancellationToken ct) =>
        await db.ConceptInterests.AsNoTracking().Where(x => x.UserId == userId).OrderBy(x => x.Concept).Select(x => x.Concept).ToArrayAsync(ct);

    public async Task<bool> RecordConceptInterestAsync(Guid userId, CommercialConcept concept, CancellationToken ct)
    {
        if (await db.ConceptInterests.AnyAsync(x => x.UserId == userId && x.Concept == concept, ct)) return true;
        db.ConceptInterests.Add(new ConceptInterest { UserId = userId, Concept = concept, CreatedAtUtc = DateTime.UtcNow });
        Audit(userId, "CommercialConceptInterestRecorded", "User", userId, concept.ToString());
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyCollection<PlacementDto>> PlacementsAsync(CancellationToken ct)
    {
        var items = await db.FeaturedPlacements.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).ToArrayAsync(ct);
        var businessNames = await db.Businesses.AsNoTracking().Where(x => items.Where(p => p.TargetType == PlacementTargetType.Business).Select(p => p.TargetId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.TradingName, ct);
        var opportunityNames = await db.WorkspaceOpportunities.AsNoTracking().Where(x => items.Where(p => p.TargetType == PlacementTargetType.WorkspaceOpportunity).Select(p => p.TargetId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Title, ct);
        var now = DateTime.UtcNow;
        return items.Select(x => new PlacementDto(x.Id, x.TargetType, x.TargetId,
            x.TargetType == PlacementTargetType.Business ? businessNames.GetValueOrDefault(x.TargetId, "Removed business") : opportunityNames.GetValueOrDefault(x.TargetId, "Removed opportunity"),
            x.Label, x.StartsAtUtc, x.EndsAtUtc, x.Priority, x.PreviewMonthlyPrice, x.Status,
            x.Status == PlacementStatus.Active && x.StartsAtUtc <= now && x.EndsAtUtc > now)).ToArray();
    }

    public async Task<PlacementDto?> CreatePlacementAsync(Guid adminId, PlacementRequest request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (request.TargetId == Guid.Empty || request.EndsAtUtc <= request.StartsAtUtc || request.EndsAtUtc - request.StartsAtUtc > TimeSpan.FromDays(90)) return null;
        var targetName = request.TargetType == PlacementTargetType.Business
            ? await db.Businesses.Where(x => x.Id == request.TargetId && x.ApprovalStatus == BusinessApprovalStatus.Approved).Select(x => x.TradingName).SingleOrDefaultAsync(ct)
            : await db.WorkspaceOpportunities.Where(x => x.Id == request.TargetId && x.Status == OpportunityStatus.Published).Select(x => x.Title).SingleOrDefaultAsync(ct);
        if (targetName is null) return null;
        var overlaps = await db.FeaturedPlacements.CountAsync(x => x.TargetType == request.TargetType && x.Status == PlacementStatus.Active && x.StartsAtUtc < request.EndsAtUtc && x.EndsAtUtc > request.StartsAtUtc, ct);
        if (overlaps >= 3 || await db.FeaturedPlacements.AnyAsync(x => x.TargetType == request.TargetType && x.TargetId == request.TargetId && x.Status == PlacementStatus.Active && x.StartsAtUtc < request.EndsAtUtc && x.EndsAtUtc > request.StartsAtUtc, ct)) return null;
        var item = new FeaturedPlacement { Id = Guid.NewGuid(), TargetType = request.TargetType, TargetId = request.TargetId, Label = request.Label.Trim(), StartsAtUtc = request.StartsAtUtc, EndsAtUtc = request.EndsAtUtc, Priority = request.Priority, PreviewMonthlyPrice = request.PreviewMonthlyPrice, CreatedByAdminUserId = adminId, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.FeaturedPlacements.Add(item);
        Audit(adminId, "FeaturedPlacementCreated", request.TargetType.ToString(), request.TargetId, $"{item.Label}; preview R{item.PreviewMonthlyPrice}/month; no billing");
        await db.SaveChangesAsync(ct);
        return new(item.Id, item.TargetType, item.TargetId, targetName, item.Label, item.StartsAtUtc, item.EndsAtUtc, item.Priority, item.PreviewMonthlyPrice, item.Status, item.StartsAtUtc <= now && item.EndsAtUtc > now);
    }

    public async Task<bool> SetPlacementStatusAsync(Guid adminId, Guid id, PlacementStatus status, CancellationToken ct)
    {
        var item = await db.FeaturedPlacements.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return false;
        if (status == PlacementStatus.Active)
        {
            var activeOverlaps = await db.FeaturedPlacements.CountAsync(x => x.Id != id && x.TargetType == item.TargetType &&
                x.Status == PlacementStatus.Active && x.StartsAtUtc < item.EndsAtUtc && x.EndsAtUtc > item.StartsAtUtc, ct);
            var targetOverlap = await db.FeaturedPlacements.AnyAsync(x => x.Id != id && x.TargetType == item.TargetType &&
                x.TargetId == item.TargetId && x.Status == PlacementStatus.Active && x.StartsAtUtc < item.EndsAtUtc && x.EndsAtUtc > item.StartsAtUtc, ct);
            if (activeOverlaps >= 3 || targetOverlap) return false;
        }
        item.Status = status; item.UpdatedAtUtc = DateTime.UtcNow;
        Audit(adminId, "FeaturedPlacementStatusChanged", item.TargetType.ToString(), item.TargetId, status.ToString());
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<CommercialInsightsDto> InsightsAsync(int periodDays, CancellationToken ct)
    {
        var days = Math.Clamp(periodDays, 1, 90); var from = DateTime.UtcNow.AddDays(-days);
        var plans = await db.PlanInterests.AsNoTracking().GroupBy(x => x.Plan).ToDictionaryAsync(x => x.Key, x => x.Count(), ct);
        var concepts = await db.ConceptInterests.AsNoTracking().GroupBy(x => x.Concept).ToDictionaryAsync(x => x.Key, x => x.Count(), ct);
        var impressions = await db.ExperienceEvents.Where(x => x.OccurredAtUtc >= from && x.EventType == "FeaturedPlacementImpression").SumAsync(x => x.Value, ct);
        var clicks = await db.ExperienceEvents.Where(x => x.OccurredAtUtc >= from && x.EventType == "FeaturedPlacementClick").SumAsync(x => x.Value, ct);
        return new(plans, concepts, impressions, clicks, impressions == 0 ? 0 : Math.Round(clicks * 100m / impressions, 1), days);
    }

    private void Audit(Guid actorId, string action, string subjectType, Guid subjectId, string details) => db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorUserId = actorId, Action = action, SubjectType = subjectType, SubjectId = subjectId, Details = details, OccurredAtUtc = DateTime.UtcNow });
}
