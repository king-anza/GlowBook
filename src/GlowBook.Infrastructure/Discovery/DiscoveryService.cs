using GlowBook.Application.Discovery;
using GlowBook.Domain.Professionals;
using GlowBook.Domain.Reviews;
using GlowBook.Domain.Commercial;
using GlowBook.Domain.Discovery;
using GlowBook.Domain.Operations;
using GlowBook.Application.Availability;
using GlowBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GlowBook.Infrastructure.Discovery;

internal sealed class DiscoveryService(GlowBookDbContext db, IAvailabilityService availabilityService) : IDiscoveryService
{
    public async Task<PagedResult<BusinessSummaryDto>> SearchAsync(DiscoveryQuery request, CancellationToken ct)
    {
        var page = Math.Clamp(request.Page, 1, 10_000); var size = Math.Clamp(request.PageSize, 1, 50);
        var query = db.Businesses.AsNoTracking().Where(x => x.ApprovalStatus == BusinessApprovalStatus.Approved)
            .Where(x => x.Locations.Any(l => l.IsPrimary && l.IsActive))
            .Where(x => db.Services.Any(s => s.BusinessId == x.Id && s.IsActive && s.Offerings.Any(o => o.IsActive && o.StaffMember.IsActive && o.StaffMember.AcceptingBookings && o.BusinessLocation.IsActive)));
        if (!string.IsNullOrWhiteSpace(request.Search)) { var term = $"%{request.Search.Trim()}%"; query = query.Where(x => EF.Functions.ILike(x.TradingName, term) || EF.Functions.ILike(x.Description, term)); }
        if (request.CategoryId.HasValue) query = query.Where(x => db.Services.Any(s => s.BusinessId == x.Id && s.IsActive && s.CategoryId == request.CategoryId && s.Offerings.Any(o => o.IsActive && o.StaffMember.IsActive && o.StaffMember.AcceptingBookings && o.BusinessLocation.IsActive)));
        if (!string.IsNullOrWhiteSpace(request.Province)) query = query.Where(x => x.Locations.Any(l => l.IsPrimary && l.Province == request.Province));
        if (!string.IsNullOrWhiteSpace(request.City)) query = query.Where(x => x.Locations.Any(l => l.IsPrimary && EF.Functions.ILike(l.City, request.City)));
        if (!string.IsNullOrWhiteSpace(request.Suburb)) query = query.Where(x => x.Locations.Any(l => l.IsPrimary && EF.Functions.ILike(l.Suburb, request.Suburb)));
        if (request.MinPrice.HasValue || request.MaxPrice.HasValue)
            query = query.Where(x => db.ServiceOfferings.Any(o =>
                o.Service.BusinessId == x.Id && o.IsActive && o.Service.IsActive && o.StaffMember.IsActive &&
                o.StaffMember.AcceptingBookings && o.BusinessLocation.IsActive &&
                (!request.MinPrice.HasValue || o.Price >= request.MinPrice) &&
                (!request.MaxPrice.HasValue || o.Price <= request.MaxPrice)));
        var useLocation = request.Latitude is >= -90 and <= 90 && request.Longitude is >= -180 and <= 180;
        var radiusKm = Math.Clamp(request.RadiusKm ?? 25, 1, 200);
        var candidates = await query.Select(x => new
        {
            x.Id,
            x.TradingName,
            Location = x.Locations.Where(l => l.IsPrimary && l.IsActive).Select(l => new { l.Latitude, l.Longitude }).Single()
        }).ToArrayAsync(ct);
        var ranked = candidates.Select(x => new
        {
            x.Id,
            x.TradingName,
            DistanceKm = useLocation && x.Location.Latitude.HasValue && x.Location.Longitude.HasValue
                ? DistanceKm(request.Latitude!.Value, request.Longitude!.Value, x.Location.Latitude.Value, x.Location.Longitude.Value)
                : (double?)null
        });
        if (useLocation) ranked = ranked.Where(x => x.DistanceKm.HasValue && x.DistanceKm <= radiusKm);
        var rankedArray = ranked.ToArray();
        var total = rankedArray.Length;
        var ids = rankedArray.Select(x => x.Id).ToArray();
        var now = DateTime.UtcNow;
        var placements = await db.FeaturedPlacements.AsNoTracking()
            .Where(x => x.TargetType == PlacementTargetType.Business && ids.Contains(x.TargetId) && x.Status == PlacementStatus.Active && x.StartsAtUtc <= now && x.EndsAtUtc > now)
            .OrderByDescending(x => x.Priority).ThenBy(x => x.CreatedAtUtc)
            .ToDictionaryAsync(x => x.TargetId, ct);
        var distances = rankedArray.ToDictionary(x => x.Id, x => x.DistanceKm);
        var businesses = (await db.Businesses.AsNoTracking().Include(x => x.Locations).Include(x => x.PortfolioImages).Where(x => ids.Contains(x.Id)).ToArrayAsync(ct)).ToDictionary(x => x.Id);
        var ratings = await db.Reviews.AsNoTracking()
            .Where(x => ids.Contains(x.BusinessId) && x.ModerationStatus == ReviewModerationStatus.Active)
            .GroupBy(x => x.BusinessId)
            .Select(x => new { BusinessId = x.Key, Average = x.Average(review => review.Rating), Count = x.Count() })
            .ToDictionaryAsync(x => x.BusinessId, ct);
        var weeklyAvailability = await db.WeeklyAvailabilities.AsNoTracking()
            .Where(x => ids.Contains(x.StaffMember.BusinessId) && x.StaffMember.IsActive && x.StaffMember.AcceptingBookings)
            .Select(x => new { x.StaffMember.BusinessId, x.DayOfWeek })
            .ToListAsync(ct);
        var availabilityByBusiness = weeklyAvailability.GroupBy(x => x.BusinessId)
            .ToDictionary(x => x.Key, x => x.Select(item => item.DayOfWeek).Distinct().ToArray());
        var items = new List<BusinessSummaryDto>();
        foreach (var id in ids) { var business = businesses[id]; var offerings = await db.ServiceOfferings.AsNoTracking().Where(o => o.Service.BusinessId == business.Id && o.IsActive && o.Service.IsActive && o.StaffMember.IsActive && o.StaffMember.AcceptingBookings && o.BusinessLocation.IsActive).Include(o => o.Service).ThenInclude(s => s.Category).ToArrayAsync(ct); var location = business.Locations.Single(x => x.IsPrimary && x.IsActive); var rating = ratings.GetValueOrDefault(business.Id); var availableDays = availabilityByBusiness.GetValueOrDefault(business.Id, []); var coverImage = business.PortfolioImages.Where(x => x.Status == PortfolioImageStatus.Active && x.ConsentConfirmedAtUtc != null).OrderBy(x => x.DisplayOrder).Select(x => x.ImageUrl).FirstOrDefault(); var placement = placements.GetValueOrDefault(id); items.Add(new(business.Id, business.TradingName, business.Description, location.City, location.Suburb, location.Province, business.IsDemo, coverImage, offerings.Min(x => x.Price), offerings.Select(x => x.Service.Category.Name).Distinct().ToArray(), (decimal)(rating?.Average ?? 0), rating?.Count ?? 0, NextAvailableDate(availableDays), distances[id], placement is not null, placement?.Label, placement?.EndsAtUtc, location.Latitude, location.Longitude)); }
        var sort = request.Sort?.Trim().ToLowerInvariant();
        IEnumerable<BusinessSummaryDto> ordered = sort switch
        {
            "distance" when useLocation => items.OrderBy(x => x.DistanceKm ?? double.MaxValue).ThenBy(x => x.TradingName),
            "price" => items.OrderBy(x => x.FromPrice).ThenByDescending(x => x.AverageRating).ThenBy(x => x.TradingName),
            "rating" => items.OrderByDescending(x => x.AverageRating).ThenByDescending(x => x.ReviewCount).ThenBy(x => x.TradingName),
            "availability" => items.OrderBy(x => x.NextAvailableDate ?? DateOnly.MaxValue).ThenByDescending(x => x.AverageRating).ThenBy(x => x.TradingName),
            _ when useLocation => items.OrderBy(x => x.DistanceKm ?? double.MaxValue).ThenByDescending(x => x.AverageRating).ThenBy(x => x.TradingName),
            _ => items.OrderByDescending(x => x.AverageRating).ThenByDescending(x => x.ReviewCount).ThenBy(x => x.NextAvailableDate ?? DateOnly.MaxValue).ThenBy(x => x.TradingName)
        };
        // Featured status creates a clearly labelled tier; the selected organic ordering remains unchanged inside each tier.
        ordered = ordered.OrderByDescending(x => x.IsFeatured);
        return new(ordered.Skip((page - 1) * size).Take(size).ToArray(), page, size, total);
    }

    private static double DistanceKm(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
    {
        const double earthRadiusKm = 6371.0088;
        static double Radians(double degrees) => degrees * Math.PI / 180;
        var latitudeDelta = Radians(toLatitude - fromLatitude);
        var longitudeDelta = Radians(toLongitude - fromLongitude);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2) + Math.Cos(Radians(fromLatitude)) * Math.Cos(Radians(toLatitude)) * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return Math.Round(earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a)), 1);
    }

    private static DateOnly? NextAvailableDate(IReadOnlyCollection<DayOfWeek> days)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var offset = 0; offset < 7; offset++)
        {
            var candidate = today.AddDays(offset);
            if (days.Contains(candidate.DayOfWeek)) return candidate;
        }
        return null;
    }

    public async Task<BusinessDetailDto?> DetailAsync(Guid id, CancellationToken ct)
    {
        var business = await db.Businesses.AsNoTracking().Include(x => x.Locations).Include(x => x.PortfolioImages).SingleOrDefaultAsync(x => x.Id == id && x.ApprovalStatus == BusinessApprovalStatus.Approved && x.Locations.Any(l => l.IsPrimary && l.IsActive), ct); if (business is null) return null;
        var services = await db.Services.AsNoTracking().Where(x => x.BusinessId == id && x.IsActive).Include(x => x.Category).Include(x => x.Offerings.Where(o => o.IsActive && o.StaffMember.IsActive && o.StaffMember.AcceptingBookings && o.BusinessLocation.IsActive)).ThenInclude(x => x.StaffMember).ToArrayAsync(ct);
        var staffRows = await db.StaffMembers.AsNoTracking().Where(x => x.BusinessId == id && x.IsActive).OrderBy(x => x.DisplayName).ToArrayAsync(ct);
        var publicImages = business.PortfolioImages.Where(x => x.Status == PortfolioImageStatus.Active && x.ConsentConfirmedAtUtc != null).OrderBy(x => x.DisplayOrder).Select(x => new PublicPortfolioImageDto(x.Id, x.ImageUrl, x.AltText, x.StaffMemberId, x.Tags)).ToArray();
        var today = DateOnly.FromDateTime(DateTime.UtcNow); var staff = new List<PublicStaffDto>();
        foreach (var person in staffRows)
        {
            var staffOfferings = services.SelectMany(x => x.Offerings.Select(o => new { Service = x, Offering = o })).Where(x => x.Offering.StaffMemberId == person.Id).ToArray();
            DateTime? next = null;
            foreach (var item in staffOfferings)
            {
                var slots = await availabilityService.SlotsAsync(person.Id, item.Offering.Id, today, today.AddDays(14), ct);
                var candidate = slots.Where(x => x.StartUtc > DateTime.UtcNow).Select(x => (DateTime?)x.StartUtc).FirstOrDefault();
                if (candidate.HasValue && (!next.HasValue || candidate < next)) next = candidate;
            }
            staff.Add(new(person.Id, person.DisplayName, person.Biography, staffOfferings.Select(x => x.Service.Category.Name).Distinct().ToArray(), next,
                person.LinkedUserId.HasValue ? "Linked Glow professional account" : "Profile managed by this approved business",
                publicImages.Where(x => x.StaffMemberId == person.Id).ToArray()));
        }
        var availability = await db.WeeklyAvailabilities.AsNoTracking().Where(x => x.StaffMember.BusinessId == id && x.StaffMember.IsActive && x.StaffMember.AcceptingBookings).Select(x => new { x.DayOfWeek, x.StartTime, x.EndTime }).ToArrayAsync(ct);
        var openingHours = availability.GroupBy(x => x.DayOfWeek).OrderBy(x => ((int)x.Key + 6) % 7).Select(x => new PublicOpeningHoursDto(x.Key.ToString(), x.Min(item => item.StartTime).ToString("HH:mm"), x.Max(item => item.EndTime).ToString("HH:mm"))).ToArray();
        var location = business.Locations.Single(x => x.IsPrimary && x.IsActive);
        var ownerVerified = await db.Users.AsNoTracking().Where(x => x.Id == business.OwnerUserId).Select(x => x.EmailConfirmed).SingleAsync(ct);
        return new(business.Id, business.TradingName, business.Description, business.CancellationPolicy, business.PublicEmail, business.PublicPhone, business.IsDemo, location.AddressLine1, location.AddressLine2, location.Suburb, location.City, location.Province, location.PostalCode, services.Where(x => x.Offerings.Count != 0).Select(s => new PublicServiceDto(s.Id, s.Category.Name, s.Name, s.Description, s.Offerings.Select(o => new PublicOfferingDto(o.Id, o.StaffMemberId, o.StaffMember.DisplayName, o.Price, o.DurationMinutes, o.BufferMinutes)).ToArray())).ToArray(), publicImages, staff, openingHours,
            new(true, ownerVerified, business.IsDemo, business.ApprovedAtUtc, business.IsDemo ? "Demo content for testing; not a claim about a real salon." : "Glow reviewed the submitted business profile. Approval does not guarantee service outcomes or individual identity."));
    }

    public async Task<IReadOnlyCollection<Guid>> SavedIdsAsync(Guid userId, CancellationToken ct) =>
        await db.SavedBusinesses.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAtUtc).Select(x => x.BusinessId).ToArrayAsync(ct);

    public async Task<bool> SaveAsync(Guid userId, Guid businessId, CancellationToken ct)
    {
        if (!await db.Businesses.AnyAsync(x => x.Id == businessId && x.ApprovalStatus == BusinessApprovalStatus.Approved, ct)) return false;
        if (!await db.SavedBusinesses.AnyAsync(x => x.UserId == userId && x.BusinessId == businessId, ct))
        {
            db.SavedBusinesses.Add(new SavedBusiness { UserId = userId, BusinessId = businessId, CreatedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    public async Task<bool> UnsaveAsync(Guid userId, Guid businessId, CancellationToken ct) =>
        await db.SavedBusinesses.Where(x => x.UserId == userId && x.BusinessId == businessId).ExecuteDeleteAsync(ct) > 0;

    public async Task<IReadOnlyCollection<BusinessSummaryDto>> RecentlyViewedAsync(Guid userId, CancellationToken ct)
    {
        var ids = await db.RecentlyViewedBusinesses.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.ViewedAtUtc).Take(20).Select(x => x.BusinessId).ToArrayAsync(ct);
        if (ids.Length == 0) return [];
        var results = await SearchAsync(new(null, null, null, null, null, null, null, null, null, null, null, 1, 50), ct);
        var map = results.Items.ToDictionary(x => x.Id);
        return ids.Where(map.ContainsKey).Select(id => map[id]).ToArray();
    }

    public async Task<bool> RecordViewAsync(Guid userId, Guid businessId, CancellationToken ct)
    {
        if (!await db.Businesses.AnyAsync(x => x.Id == businessId && x.ApprovalStatus == BusinessApprovalStatus.Approved, ct)) return false;
        var item = await db.RecentlyViewedBusinesses.SingleOrDefaultAsync(x => x.UserId == userId && x.BusinessId == businessId, ct);
        if (item is null) db.RecentlyViewedBusinesses.Add(item = new RecentlyViewedBusiness { UserId = userId, BusinessId = businessId });
        item.ViewedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        var staleIds = await db.RecentlyViewedBusinesses.Where(x => x.UserId == userId).OrderByDescending(x => x.ViewedAtUtc).Skip(20).Select(x => x.BusinessId).ToArrayAsync(ct);
        if (staleIds.Length > 0) await db.RecentlyViewedBusinesses.Where(x => x.UserId == userId && staleIds.Contains(x.BusinessId)).ExecuteDeleteAsync(ct);
        return true;
    }

    public async Task ClearRecentlyViewedAsync(Guid userId, CancellationToken ct) =>
        await db.RecentlyViewedBusinesses.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyCollection<DiscoveryCollectionDto>> CollectionsAsync(double? latitude, double? longitude, CancellationToken ct)
    {
        var results = await SearchAsync(new(null, null, null, null, null, null, null, latitude, longitude, latitude.HasValue ? 50 : null, null, 1, 50), ct);
        var all = results.Items.ToArray();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var weekend = Enumerable.Range(0, 8).Select(today.AddDays).Where(x => x.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday).First();
        var collections = new List<DiscoveryCollectionDto>
        {
            new("popular-nearby", "Popular nearby", "Well-reviewed salons in the current search area.", "Sorted by verified review count, then rating; distance is used only when location is shared.", all.OrderByDescending(x => x.ReviewCount).ThenByDescending(x => x.AverageRating).Take(8).ToArray()),
            new("available-soon", "Available today or this weekend", "Professionals with published weekly availability.", "Includes salons whose next published availability date is today or no later than the coming weekend.", all.Where(x => x.NextAvailableDate is not null && x.NextAvailableDate <= weekend).OrderBy(x => x.NextAvailableDate).Take(8).ToArray()),
            new("highly-rated", "Highly rated", "Consistently strong customer feedback.", "Requires at least three active reviews; ordered by rating, then review count.", all.Where(x => x.ReviewCount >= 3).OrderByDescending(x => x.AverageRating).ThenByDescending(x => x.ReviewCount).Take(8).ToArray())
        };
        var now = DateTime.UtcNow;
        var curated = await db.CuratedDiscoveryCollections.AsNoTracking().Include(x => x.Businesses)
            .Where(x => x.IsActive && x.StartsAtUtc <= now && x.EndsAtUtc > now).OrderBy(x => x.CreatedAtUtc).ToArrayAsync(ct);
        var map = all.ToDictionary(x => x.Id);
        collections.AddRange(curated.Select(x => new DiscoveryCollectionDto(x.Slug, x.Title, x.Description,
            "Selected by Glow administrators from approved salons; displayed in the saved editorial order.",
            x.Businesses.OrderBy(item => item.DisplayOrder).Where(item => map.ContainsKey(item.BusinessId)).Select(item => map[item.BusinessId]).ToArray())));
        return collections.Where(x => x.Items.Count > 0).ToArray();
    }

    public async Task<IReadOnlyCollection<CuratedCollectionDto>> CuratedCollectionsAsync(CancellationToken ct) =>
        await db.CuratedDiscoveryCollections.AsNoTracking().Include(x => x.Businesses).OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new CuratedCollectionDto(x.Id, x.Title, x.Description, x.Slug, x.StartsAtUtc, x.EndsAtUtc, x.IsActive, x.Businesses.OrderBy(item => item.DisplayOrder).Select(item => item.BusinessId).ToArray())).ToArrayAsync(ct);

    public async Task<CuratedCollectionDto?> CreateCuratedCollectionAsync(Guid adminId, CuratedCollectionRequest request, CancellationToken ct)
    {
        var ids = request.BusinessIds.Distinct().ToArray();
        if (request.EndsAtUtc <= request.StartsAtUtc || request.EndsAtUtc - request.StartsAtUtc > TimeSpan.FromDays(120) || ids.Length is < 1 or > 12) return null;
        if (await db.Businesses.CountAsync(x => ids.Contains(x.Id) && x.ApprovalStatus == BusinessApprovalStatus.Approved, ct) != ids.Length) return null;
        var baseSlug = string.Join('-', request.Title.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Replace("&", "and");
        var slug = $"{baseSlug}-{Guid.NewGuid().ToString("N")[..6]}";
        var item = new CuratedDiscoveryCollection { Id = Guid.NewGuid(), Title = request.Title.Trim(), Description = request.Description.Trim(), Slug = slug, StartsAtUtc = request.StartsAtUtc, EndsAtUtc = request.EndsAtUtc, IsActive = true, CreatedByAdminUserId = adminId, CreatedAtUtc = DateTime.UtcNow };
        item.Businesses = ids.Select((id, index) => new CuratedDiscoveryCollectionBusiness { Collection = item, CollectionId = item.Id, BusinessId = id, DisplayOrder = index }).ToArray();
        db.CuratedDiscoveryCollections.Add(item);
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorUserId = adminId, Action = "DiscoveryCollectionCreated", SubjectType = "DiscoveryCollection", SubjectId = item.Id, Details = item.Title, OccurredAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        return new(item.Id, item.Title, item.Description, item.Slug, item.StartsAtUtc, item.EndsAtUtc, item.IsActive, ids);
    }

    public async Task<bool> SetCuratedCollectionActiveAsync(Guid adminId, Guid id, bool active, CancellationToken ct)
    {
        var item = await db.CuratedDiscoveryCollections.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (item is null) return false;
        item.IsActive = active;
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorUserId = adminId, Action = "DiscoveryCollectionStatusChanged", SubjectType = "DiscoveryCollection", SubjectId = id, Details = active ? "Active" : "Paused", OccurredAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct); return true;
    }
}
