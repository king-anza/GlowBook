using GlowBook.Application.Operations;
using GlowBook.Domain.Bookings;
using GlowBook.Domain.Operations;
using GlowBook.Domain.Professionals;
using GlowBook.Domain.Reviews;
using GlowBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GlowBook.Infrastructure.Operations;

internal sealed class OperationsService(GlowBookDbContext db) : IOperationsService
{
    private const int AnalyticsRetentionDays = 90;
    private const int ProductFeedbackRetentionDays = 730;
    private const int PostBookingSurveyRetentionDays = 730;
    private static readonly string[] ExperienceEvents = ["SearchPerformed", "SearchSucceeded", "SearchNoResults", "SearchAbandoned", "BookingStarted", "BookingCompleted", "OnboardingCompleted", "FeaturedPlacementImpression", "FeaturedPlacementClick", "PlanComparisonViewed", "BusinessShared", "ServiceShared", "OpportunityShared"];

    public async Task<IReadOnlyCollection<AdminUserDto>> UsersAsync(int page, int pageSize, CancellationToken ct) => await db.Users.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Skip((Math.Clamp(page, 1, 10_000) - 1) * Math.Clamp(pageSize, 1, 100)).Take(Math.Clamp(pageSize, 1, 100)).Select(x => new AdminUserDto(x.Id, x.Email ?? string.Empty, x.DisplayName, x.AccountStatus, x.CreatedAtUtc)).ToListAsync(ct);
    public async Task<IReadOnlyCollection<AuditLogDto>> AuditAsync(int page, int pageSize, CancellationToken ct) => await db.AuditLogs.AsNoTracking().OrderByDescending(x => x.OccurredAtUtc).Skip((Math.Clamp(page, 1, 10_000) - 1) * Math.Clamp(pageSize, 1, 100)).Take(Math.Clamp(pageSize, 1, 100)).Select(x => new AuditLogDto(x.Id, x.ActorUserId, x.Action, x.SubjectType, x.SubjectId, x.Details, x.OccurredAtUtc)).ToListAsync(ct);

    public async Task<SafetyCaseDto?> CreateSafetyCaseAsync(Guid reporterId, SafetyCaseRequest request, CancellationToken ct)
    {
        if (!await SubjectExistsAsync(reporterId, request.SubjectType, request.SubjectId, ct)) return null;
        var duplicate = await db.SafetyCases.AnyAsync(x => x.ReporterUserId == reporterId && x.SubjectType == request.SubjectType
            && x.SubjectId == request.SubjectId && x.Category == request.Category
            && (x.Status == SafetyCaseStatus.Submitted || x.Status == SafetyCaseStatus.UnderReview), ct);
        if (duplicate) return null;
        var now = DateTime.UtcNow;
        var item = new SafetyCase
        {
            Id = Guid.NewGuid(), ReporterUserId = reporterId, SubjectType = request.SubjectType,
            SubjectId = request.SubjectId, Category = request.Category, Priority = Priority(request.Category),
            Details = request.Details.Trim(), CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.SafetyCases.Add(item);
        db.AuditLogs.Add(Audit(reporterId, "SafetyCaseSubmitted", "SafetyCase", item.Id, $"{item.SubjectType}:{item.SubjectId} · {item.Category}"));
        await db.SaveChangesAsync(ct);
        return await MapSafetyCaseAsync(item, ct);
    }

    public async Task<IReadOnlyCollection<SafetyCaseDto>> OwnSafetyCasesAsync(Guid reporterId, CancellationToken ct)
    {
        var items = await db.SafetyCases.AsNoTracking().Where(x => x.ReporterUserId == reporterId)
            .OrderByDescending(x => x.CreatedAtUtc).Take(100).ToArrayAsync(ct);
        return await MapSafetyCasesAsync(items, ct);
    }

    public async Task<bool> BlockBusinessAsync(Guid userId, Guid businessId, CancellationToken ct)
    {
        if (!await db.Businesses.AnyAsync(x => x.Id == businessId, ct)) return false;
        if (await db.UserBlocks.AnyAsync(x => x.UserId == userId && x.SubjectType == "Business" && x.SubjectId == businessId, ct)) return true;
        db.UserBlocks.Add(new UserBlock { UserId = userId, SubjectType = "Business", SubjectId = businessId, CreatedAtUtc = DateTime.UtcNow });
        db.AuditLogs.Add(Audit(userId, "BusinessBlocked", "Business", businessId, null));
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> UnblockBusinessAsync(Guid userId, Guid businessId, CancellationToken ct)
    {
        var item = await db.UserBlocks.SingleOrDefaultAsync(x => x.UserId == userId && x.SubjectType == "Business" && x.SubjectId == businessId, ct);
        if (item is null) return false;
        db.UserBlocks.Remove(item);
        db.AuditLogs.Add(Audit(userId, "BusinessUnblocked", "Business", businessId, null));
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyCollection<Guid>> BlockedBusinessesAsync(Guid userId, CancellationToken ct) =>
        await db.UserBlocks.AsNoTracking().Where(x => x.UserId == userId && x.SubjectType == "Business")
            .OrderByDescending(x => x.CreatedAtUtc).Select(x => x.SubjectId).ToArrayAsync(ct);

    public async Task<IReadOnlyCollection<SafetyCaseDto>> SafetyCasesAsync(string? search, string? status, CancellationToken ct)
    {
        var query = db.SafetyCases.AsNoTracking().AsQueryable();
        if (Enum.TryParse<SafetyCaseStatus>(status, true, out var parsed)) query = query.Where(x => x.Status == parsed);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.Details, term) || EF.Functions.ILike(x.SubjectType, term));
        }
        var items = await query
            .OrderBy(x => x.Priority == SafetyCasePriority.Critical ? 0 : x.Priority == SafetyCasePriority.High ? 1 : 2)
            .ThenBy(x => x.CreatedAtUtc).Take(200).ToArrayAsync(ct);
        return await MapSafetyCasesAsync(items, ct);
    }

    public async Task<bool> ReviewSafetyCaseAsync(Guid actorId, Guid caseId, SafetyCaseDecisionRequest request, CancellationToken ct)
    {
        if (request.Status is not (SafetyCaseStatus.UnderReview or SafetyCaseStatus.Actioned or SafetyCaseStatus.Dismissed)) return false;
        if (request.Status == SafetyCaseStatus.Actioned && request.Resolution == SafetyResolution.None) return false;
        var item = await db.SafetyCases.SingleOrDefaultAsync(x => x.Id == caseId, ct);
        if (item is null) return false;
        var now = DateTime.UtcNow;
        item.Status = request.Status;
        item.Resolution = request.Resolution;
        item.DecisionReason = request.Reason.Trim();
        item.UpdatedAtUtc = now;
        item.ResolvedAtUtc = request.Status is SafetyCaseStatus.Actioned or SafetyCaseStatus.Dismissed ? now : null;
        if (request.Status == SafetyCaseStatus.Actioned && request.Resolution == SafetyResolution.BusinessSuspended && item.SubjectType == "Business")
        {
            var business = await db.Businesses.SingleOrDefaultAsync(x => x.Id == item.SubjectId, ct);
            if (business is not null)
            {
                business.ApprovalStatus = BusinessApprovalStatus.Suspended; business.ConcurrencyToken = Guid.NewGuid(); business.ReviewReason = item.DecisionReason; business.UpdatedAtUtc = now;
                db.Notifications.Add(new Notification { Id = Guid.NewGuid(), RecipientUserId = business.OwnerUserId,
                    EventType = "AccountSuspended", SubjectType = "Business", SubjectId = business.Id,
                    Title = "Studio suspended", Message = $"Your studio was suspended. {item.DecisionReason}",
                    ActionUrl = "/professional/onboarding", CreatedAtUtc = now });
            }
        }
        if (request.Status == SafetyCaseStatus.Actioned && request.Resolution == SafetyResolution.ContentRemoved && item.SubjectType == "PortfolioImage")
        {
            var image = await db.PortfolioImages.Include(x => x.Business).SingleOrDefaultAsync(x => x.Id == item.SubjectId, ct);
            if (image is not null)
            {
                image.Status = PortfolioImageStatus.Hidden;
                db.Notifications.Add(new Notification { Id = Guid.NewGuid(), RecipientUserId = image.Business.OwnerUserId,
                    EventType = "PortfolioImageRemoved", SubjectType = "PortfolioImage", SubjectId = image.Id,
                    Title = "Portfolio image removed", Message = $"A portfolio image was removed. {item.DecisionReason}",
                    ActionUrl = "/professional/profile", CreatedAtUtc = now });
            }
        }
        db.AuditLogs.Add(Audit(actorId, "SafetyCaseReviewed", "SafetyCase", item.Id, $"{item.Status} · {item.Resolution} · {item.DecisionReason}"));
        db.AuditLogs.Add(Audit(actorId, "SafetyEnforcementUpdated", item.SubjectType, item.SubjectId, $"Case {item.Id} · {item.Resolution}"));
        db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(), RecipientUserId = item.ReporterUserId, EventType = "SafetyCaseUpdated",
            SubjectType = "SafetyCase", SubjectId = item.Id, Title = "Safety report updated",
            Message = $"Your report is now {item.Status.ToString().ToLowerInvariant()}.", ActionUrl = "/safety", CreatedAtUtc = now
        });
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyCollection<AuditLogDto>> EntityHistoryAsync(string subjectType, Guid subjectId, CancellationToken ct) =>
        await db.AuditLogs.AsNoTracking().Where(x => x.SubjectType == subjectType && x.SubjectId == subjectId)
            .OrderByDescending(x => x.OccurredAtUtc).Take(100)
            .Select(x => new AuditLogDto(x.Id, x.ActorUserId, x.Action, x.SubjectType, x.SubjectId, x.Details, x.OccurredAtUtc)).ToArrayAsync(ct);

    public async Task RecordExperienceAsync(ExperienceEventRequest request, CancellationToken ct)
    {
        if (!ExperienceEvents.Contains(request.EventType, StringComparer.Ordinal)) return;
        var cutoff = DateTime.UtcNow.AddDays(-AnalyticsRetentionDays);
        await db.ExperienceEvents.Where(x => x.OccurredAtUtc < cutoff).ExecuteDeleteAsync(ct);
        db.ExperienceEvents.Add(new ExperienceEvent { Id = Guid.NewGuid(), EventType = request.EventType, Value = request.Value, OccurredAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }

    public async Task<ExperienceAnalyticsDto> ExperienceAnalyticsAsync(int periodDays, CancellationToken ct)
    {
        periodDays = periodDays is 7 or 30 or 90 ? periodDays : 30;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fromDate = today.AddDays(-(periodDays - 1));
        var from = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var events = await db.ExperienceEvents.AsNoTracking().Where(x => x.OccurredAtUtc >= from).ToArrayAsync(ct);
        var searches = events.Count(x => x.EventType == "SearchPerformed");
        var successful = events.Count(x => x.EventType == "SearchSucceeded");
        var starts = events.Count(x => x.EventType == "BookingStarted");
        var completions = events.Count(x => x.EventType == "BookingCompleted");
        var repeatCustomers = await db.Bookings.AsNoTracking().Where(x => x.CreatedAtUtc >= from && x.Status == BookingStatus.Completed)
            .GroupBy(x => x.CustomerUserId).CountAsync(x => x.Count() > 1, ct);
        var onboarding = await db.Businesses.AsNoTracking().CountAsync(x => x.SubmittedAtUtc >= from, ct);
        var daily = Enumerable.Range(0, periodDays).Select(offset => fromDate.AddDays(offset)).Select(date =>
        {
            var items = events.Where(x => DateOnly.FromDateTime(x.OccurredAtUtc) == date).ToArray();
            return new ExperienceAnalyticsPointDto(date, items.Count(x => x.EventType == "SearchPerformed"),
                items.Count(x => x.EventType == "SearchSucceeded"), items.Count(x => x.EventType == "BookingCompleted"));
        }).ToArray();
        return new(periodDays, searches, successful, Percent(successful, searches), events.Count(x => x.EventType == "SearchAbandoned"),
            starts, completions, Percent(completions, starts), repeatCustomers, onboarding, AnalyticsRetentionDays, daily);
    }

    public async Task<ProductFeedbackDto?> CreateSuggestionAsync(Guid reporterId, ProductSuggestionRequest request, CancellationToken ct)
    {
        if (request.Category is not (ProductFeedbackCategory.Feature or ProductFeedbackCategory.Service or ProductFeedbackCategory.Provider or ProductFeedbackCategory.BookingFriction or ProductFeedbackCategory.Other)) return null;
        await PurgeExpiredProductFeedbackAsync(ct);
        var now = DateTime.UtcNow;
        var item = new ProductFeedback { Id = Guid.NewGuid(), ReporterUserId = reporterId, Kind = ProductFeedbackKind.Suggestion,
            Category = request.Category, IsAnonymous = request.Anonymous, Details = request.Details.Trim(), CreatedAtUtc = now, UpdatedAtUtc = now };
        db.ProductFeedback.Add(item);
        db.AuditLogs.Add(Audit(reporterId, "ProductSuggestionSubmitted", "ProductFeedback", item.Id, $"{item.Category} · anonymous:{item.IsAnonymous}"));
        await db.SaveChangesAsync(ct);
        return await MapProductFeedbackAsync(item, ct);
    }

    public async Task<ProductFeedbackDto?> CreateSearchGapAsync(Guid? reporterId, SearchGapRequest request, CancellationToken ct)
    {
        if (request.Category is not (ProductFeedbackCategory.Style or ProductFeedbackCategory.Specialist or ProductFeedbackCategory.PriceRange or ProductFeedbackCategory.Location or ProductFeedbackCategory.HomeService or ProductFeedbackCategory.Availability or ProductFeedbackCategory.Other)
            || request.MinimumPrice.HasValue && request.MaximumPrice.HasValue && request.MinimumPrice > request.MaximumPrice) return null;
        await PurgeExpiredProductFeedbackAsync(ct);
        var now = DateTime.UtcNow;
        var item = new ProductFeedback { Id = Guid.NewGuid(), ReporterUserId = reporterId, Kind = ProductFeedbackKind.SearchGap,
            Category = request.Category, IsAnonymous = true, Details = request.Details.Trim(), SearchTerm = Normalise(request.SearchTerm), City = Normalise(request.City),
            MinimumPrice = request.MinimumPrice, MaximumPrice = request.MaximumPrice, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.ProductFeedback.Add(item);
        db.AuditLogs.Add(new AuditLog { Id = Guid.NewGuid(), ActorUserId = reporterId, Action = "SearchGapSubmitted", SubjectType = "ProductFeedback", SubjectId = item.Id, Details = item.Category.ToString(), OccurredAtUtc = now });
        await db.SaveChangesAsync(ct);
        return await MapProductFeedbackAsync(item, ct);
    }

    public Task<ProductFeedbackDto?> CreateProviderSuggestionAsync(Guid reporterId, ProviderFeedbackRequest request, CancellationToken ct) =>
        CreateProviderFeedbackAsync(reporterId, ProductFeedbackKind.ProviderSuggestion, request,
            [ProductFeedbackCategory.Calendar, ProductFeedbackCategory.Portfolio, ProductFeedbackCategory.Promotion,
             ProductFeedbackCategory.Staff, ProductFeedbackCategory.Reminder, ProductFeedbackCategory.Reporting,
             ProductFeedbackCategory.Other], ct);

    public Task<ProductFeedbackDto?> CreateProviderTrendAsync(Guid reporterId, ProviderFeedbackRequest request, CancellationToken ct) =>
        CreateProviderFeedbackAsync(reporterId, ProductFeedbackKind.ProviderTrend, request,
            [ProductFeedbackCategory.OfflineDemand, ProductFeedbackCategory.SeasonalChange,
             ProductFeedbackCategory.MissingService, ProductFeedbackCategory.PriceObjection,
             ProductFeedbackCategory.Other], ct);

    public async Task<IReadOnlyCollection<PostBookingSurveyDto>> PostBookingSurveysAsync(Guid customerId, CancellationToken ct)
    {
        await PurgeExpiredPostBookingSurveysAsync(ct);
        var bookingIds = await db.Bookings.AsNoTracking()
            .Where(x => x.CustomerUserId == customerId && x.Status == BookingStatus.Completed)
            .OrderByDescending(x => x.EndUtc).Take(50).Select(x => x.Id).ToArrayAsync(ct);
        var submitted = await db.PostBookingSurveys.AsNoTracking().Where(x => x.CustomerUserId == customerId && bookingIds.Contains(x.BookingId))
            .ToDictionaryAsync(x => x.BookingId, ct);
        return bookingIds.Select(id => submitted.TryGetValue(id, out var item)
            ? MapSurvey(item)
            : new PostBookingSurveyDto(id, SurveyVariant(id), false, null, null, null, null, null, null)).ToArray();
    }

    public async Task<PostBookingSurveyDto?> CreatePostBookingSurveyAsync(Guid customerId, Guid bookingId, PostBookingSurveyRequest request, CancellationToken ct)
    {
        await PurgeExpiredPostBookingSurveysAsync(ct);
        var eligible = await db.Bookings.AsNoTracking().AnyAsync(x => x.Id == bookingId && x.CustomerUserId == customerId && x.Status == BookingStatus.Completed, ct);
        if (!eligible || request.Variant != SurveyVariant(bookingId) || await db.PostBookingSurveys.AnyAsync(x => x.BookingId == bookingId, ct)) return null;
        var nextService = Normalise(request.NextDesiredService);
        var valid = request.Variant == 1
            ? request.DiscoverySource.HasValue && request.ProviderChoiceReason.HasValue && nextService is not null
            : request.PriceExperience.HasValue && request.BookingHesitation.HasValue && nextService is not null;
        if (!valid) return null;
        var item = new PostBookingSurvey
        {
            Id = Guid.NewGuid(), BookingId = bookingId, CustomerUserId = customerId, Variant = request.Variant,
            DiscoverySource = request.Variant == 1 ? request.DiscoverySource : null,
            ProviderChoiceReason = request.Variant == 1 ? request.ProviderChoiceReason : null,
            PriceExperience = request.Variant == 2 ? request.PriceExperience : null,
            BookingHesitation = request.Variant == 2 ? request.BookingHesitation : null,
            NextDesiredService = nextService, CreatedAtUtc = DateTime.UtcNow
        };
        db.PostBookingSurveys.Add(item);
        db.AuditLogs.Add(Audit(customerId, "PostBookingSurveySubmitted", "Booking", bookingId, $"Variant {request.Variant}"));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return null; }
        return MapSurvey(item);
    }

    public async Task<IReadOnlyCollection<ProductFeedbackDto>> ProductFeedbackAsync(string? status, CancellationToken ct)
    {
        var query = db.ProductFeedback.AsNoTracking().AsQueryable();
        if (Enum.TryParse<ProductFeedbackStatus>(status, true, out var parsed)) query = query.Where(x => x.Status == parsed);
        var items = await query.OrderBy(x => x.Status == ProductFeedbackStatus.Received ? 0 : x.Status == ProductFeedbackStatus.Reviewing ? 1 : 2)
            .ThenByDescending(x => x.CreatedAtUtc).Take(300).ToArrayAsync(ct);
        var reporterIds = items.Where(x => !x.IsAnonymous && x.ReporterUserId.HasValue).Select(x => x.ReporterUserId!.Value).Distinct().ToArray();
        var reporters = await db.Users.AsNoTracking().Where(x => reporterIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        var businessIds = items.Where(x => x.BusinessId.HasValue).Select(x => x.BusinessId!.Value).Distinct().ToArray();
        var businesses = await db.Businesses.AsNoTracking().Where(x => businessIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.TradingName, ct);
        var itemIds = items.Select(x => x.Id).ToArray();
        var votes = await db.ProductFeedbackVotes.AsNoTracking().Where(x => itemIds.Contains(x.ProductFeedbackId))
            .GroupBy(x => x.ProductFeedbackId).ToDictionaryAsync(x => x.Key, x => x.Count(), ct);
        return items.Select(x => MapProductFeedback(x, !x.IsAnonymous && x.ReporterUserId.HasValue
            ? reporters.GetValueOrDefault(x.ReporterUserId.Value) : null,
            x.BusinessId.HasValue ? businesses.GetValueOrDefault(x.BusinessId.Value) : null, votes.GetValueOrDefault(x.Id))).ToArray();
    }

    public async Task<bool> ReviewProductFeedbackAsync(Guid actorId, Guid id, ProductFeedbackDecisionRequest request, CancellationToken ct)
    {
        if (request.Status is not (ProductFeedbackStatus.Researching or ProductFeedbackStatus.Planned or ProductFeedbackStatus.Building
            or ProductFeedbackStatus.Released or ProductFeedbackStatus.NotPlanned)) return false;
        var item = await db.ProductFeedback.SingleOrDefaultAsync(x => x.Id == id, ct); if (item is null) return false;
        var title = Normalise(request.PublicTitle); var summary = Normalise(request.PublicSummary);
        if (request.IsPublic && (item.Kind != ProductFeedbackKind.Suggestion || title is null || title.Length < 5 || summary is null || summary.Length < 20)) return false;
        item.Status = request.Status; item.AdminNote = Normalise(request.Note); item.IsPublic = request.IsPublic;
        item.PublicTitle = request.IsPublic ? title : null; item.PublicSummary = request.IsPublic ? summary : null; item.UpdatedAtUtc = DateTime.UtcNow;
        db.AuditLogs.Add(Audit(actorId, "ProductFeedbackReviewed", "ProductFeedback", item.Id, $"{item.Status} · {item.AdminNote}"));
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<IReadOnlyCollection<ProductProposalDto>> ProductProposalsAsync(Guid? userId, CancellationToken ct)
    {
        var items = await db.ProductFeedback.AsNoTracking().Where(x => x.IsPublic && x.Kind == ProductFeedbackKind.Suggestion)
            .OrderByDescending(x => x.UpdatedAtUtc).Take(100).ToArrayAsync(ct);
        var ids = items.Select(x => x.Id).ToArray();
        var votes = await db.ProductFeedbackVotes.AsNoTracking().Where(x => ids.Contains(x.ProductFeedbackId))
            .GroupBy(x => x.ProductFeedbackId).ToDictionaryAsync(x => x.Key, x => x.Count(), ct);
        var ownVotes = userId.HasValue
            ? await db.ProductFeedbackVotes.AsNoTracking().Where(x => x.UserId == userId.Value && ids.Contains(x.ProductFeedbackId)).Select(x => x.ProductFeedbackId).ToArrayAsync(ct)
            : [];
        return items.Select(x => new ProductProposalDto(x.Id, x.Category, x.Status, x.PublicTitle!, x.PublicSummary!,
            votes.GetValueOrDefault(x.Id), ownVotes.Contains(x.Id), x.UpdatedAtUtc)).ToArray();
    }

    public async Task<bool> SetProductProposalVoteAsync(Guid userId, Guid id, bool vote, CancellationToken ct)
    {
        if (!await db.ProductFeedback.AnyAsync(x => x.Id == id && x.IsPublic && x.Kind == ProductFeedbackKind.Suggestion, ct)) return false;
        var existing = await db.ProductFeedbackVotes.SingleOrDefaultAsync(x => x.ProductFeedbackId == id && x.UserId == userId, ct);
        if (vote && existing is null) db.ProductFeedbackVotes.Add(new ProductFeedbackVote { ProductFeedbackId = id, UserId = userId, CreatedAtUtc = DateTime.UtcNow });
        if (!vote && existing is not null) db.ProductFeedbackVotes.Remove(existing);
        if (vote == (existing is not null)) return true;
        db.AuditLogs.Add(Audit(userId, vote ? "ProductProposalSupported" : "ProductProposalSupportRemoved", "ProductFeedback", id, null));
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<CustomerInsightsDto> CustomerInsightsAsync(int periodDays, CancellationToken ct)
    {
        periodDays = periodDays is 30 or 90 or 365 ? periodDays : 90;
        var from = DateTime.UtcNow.AddDays(-periodDays);
        var reviews = await db.Reviews.AsNoTracking().Where(x => x.CreatedAtUtc >= from && x.ModerationStatus == ReviewModerationStatus.Active).ToArrayAsync(ct);
        var feedback = await db.ProductFeedback.AsNoTracking().Where(x => x.CreatedAtUtc >= from).ToArrayAsync(ct);
        var events = await db.ExperienceEvents.AsNoTracking().Where(x => x.OccurredAtUtc >= from).ToArrayAsync(ct);
        var bookings = await db.Bookings.AsNoTracking().Where(x => x.CreatedAtUtc >= from)
            .Select(x => new { x.CustomerUserId, x.Status, x.StartUtc, x.BusinessLocation.City }).ToArrayAsync(ct);
        var saves = await db.SavedBusinesses.AsNoTracking().CountAsync(x => x.CreatedAtUtc >= from, ct);
        var dimensions = new[]
        {
            Dimension("Result", reviews.Select(x => x.ResultRating)), Dimension("Professionalism", reviews.Select(x => x.ProfessionalismRating)),
            Dimension("Punctuality", reviews.Select(x => x.PunctualityRating)), Dimension("Cleanliness", reviews.Select(x => x.CleanlinessRating)),
            Dimension("Value", reviews.Select(x => x.ValueRating)), Dimension("Communication", reviews.Select(x => x.CommunicationRating))
        }.Where(x => x.Count > 0).ToArray();
        var categories = feedback.Where(x => x.Kind is ProductFeedbackKind.Suggestion or ProductFeedbackKind.ProviderSuggestion)
            .GroupBy(x => x.Category.ToString()).OrderByDescending(x => x.Count()).Take(8).Select(x => new CustomerInsightBreakdownDto(x.Key, x.Count())).ToArray();
        var regions = bookings.Where(x => !string.IsNullOrWhiteSpace(x.City)).GroupBy(x => x.City).OrderByDescending(x => x.Count()).Take(8)
            .Select(x => new CustomerInsightBreakdownDto(x.Key, x.Count())).ToArray();
        var seasonal = bookings.GroupBy(x => x.StartUtc.ToString("yyyy-MM")).OrderBy(x => x.Key)
            .Select(x => new CustomerInsightBreakdownDto(x.Key, x.Count())).ToArray();
        var completedByCustomer = bookings.Where(x => x.Status == BookingStatus.Completed).GroupBy(x => x.CustomerUserId);
        return new CustomerInsightsDto(periodDays, reviews.Length == 0 ? 0 : Math.Round((decimal)reviews.Average(x => x.Rating), 1), reviews.Length,
            feedback.Count(x => x.Kind is ProductFeedbackKind.Suggestion or ProductFeedbackKind.ProviderSuggestion),
            feedback.Count(x => x.Kind == ProductFeedbackKind.SearchGap), saves, events.Count(x => x.EventType == "SearchAbandoned"),
            bookings.Count(x => x.Status == BookingStatus.Cancelled), completedByCustomer.Count(x => x.Count() > 1), dimensions, categories, regions, seasonal);
    }

    public async Task<IReadOnlyCollection<InsightBacklogItemDto>> InsightBacklogAsync(CancellationToken ct) =>
        await db.InsightBacklogItems.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(200)
            .Select(x => new InsightBacklogItemDto(x.Id, x.SourceFeedbackId, x.Title, x.Evidence, x.Frequency, x.AffectedSegment,
                x.BusinessValue, x.Effort, x.PrivacySafetyAssessment, x.CreatedAtUtc)).ToArrayAsync(ct);

    public async Task<InsightBacklogItemDto?> CreateInsightBacklogAsync(Guid actorId, InsightBacklogRequest request, CancellationToken ct)
    {
        if (request.SourceFeedbackId.HasValue && !await db.ProductFeedback.AnyAsync(x => x.Id == request.SourceFeedbackId, ct)) return null;
        var item = new InsightBacklogItem { Id = Guid.NewGuid(), SourceFeedbackId = request.SourceFeedbackId, CreatedByAdminUserId = actorId,
            Title = request.Title.Trim(), Evidence = request.Evidence.Trim(), Frequency = request.Frequency,
            AffectedSegment = request.AffectedSegment.Trim(), BusinessValue = request.BusinessValue.Trim(), Effort = request.Effort,
            PrivacySafetyAssessment = request.PrivacySafetyAssessment.Trim(), CreatedAtUtc = DateTime.UtcNow };
        db.InsightBacklogItems.Add(item);
        db.AuditLogs.Add(Audit(actorId, "InsightPromotedToBacklog", "InsightBacklogItem", item.Id, $"{item.Title} · frequency:{item.Frequency}"));
        await db.SaveChangesAsync(ct);
        return new(item.Id, item.SourceFeedbackId, item.Title, item.Evidence, item.Frequency, item.AffectedSegment,
            item.BusinessValue, item.Effort, item.PrivacySafetyAssessment, item.CreatedAtUtc);
    }

    private async Task<bool> SubjectExistsAsync(Guid reporterId, string type, Guid id, CancellationToken ct) => type switch
    {
        "Business" => await db.Businesses.AnyAsync(x => x.Id == id, ct),
        "Booking" => await db.Bookings.AnyAsync(x => x.Id == id && (x.CustomerUserId == reporterId || x.Business.OwnerUserId == reporterId), ct),
        "PortfolioImage" => await db.PortfolioImages.AnyAsync(x => x.Id == id, ct),
        "WorkspaceOpportunity" => await db.WorkspaceOpportunities.AnyAsync(x => x.Id == id, ct),
        "Review" => await db.Reviews.AnyAsync(x => x.Id == id, ct),
        _ => false
    };

    private async Task<IReadOnlyCollection<SafetyCaseDto>> MapSafetyCasesAsync(IEnumerable<SafetyCase> items, CancellationToken ct)
    {
        var result = new List<SafetyCaseDto>();
        foreach (var item in items) result.Add(await MapSafetyCaseAsync(item, ct));
        return result;
    }

    private async Task<SafetyCaseDto> MapSafetyCaseAsync(SafetyCase item, CancellationToken ct) => new(item.Id, item.SubjectType,
        item.SubjectId, await SubjectLabelAsync(item.SubjectType, item.SubjectId, ct), item.Category, item.Status, item.Priority,
        item.Resolution, item.Details, item.DecisionReason, item.CreatedAtUtc, item.UpdatedAtUtc);

    private async Task<string> SubjectLabelAsync(string type, Guid id, CancellationToken ct) => type switch
    {
        "Business" => await db.Businesses.Where(x => x.Id == id).Select(x => x.TradingName).SingleOrDefaultAsync(ct) ?? "Business",
        "Booking" => await db.Bookings.Where(x => x.Id == id).Select(x => x.ServiceNameSnapshot).SingleOrDefaultAsync(ct) ?? "Booking",
        "PortfolioImage" => await db.PortfolioImages.Where(x => x.Id == id).Select(x => x.Business.TradingName + " image").SingleOrDefaultAsync(ct) ?? "Portfolio image",
        "WorkspaceOpportunity" => await db.WorkspaceOpportunities.Where(x => x.Id == id).Select(x => x.Title).SingleOrDefaultAsync(ct) ?? "Workspace opportunity",
        "Review" => "Customer review",
        _ => type
    };

    private static SafetyCasePriority Priority(SafetyCaseCategory category) => category switch
    {
        SafetyCaseCategory.UnsafeConduct or SafetyCaseCategory.Harassment or SafetyCaseCategory.Discrimination => SafetyCasePriority.Critical,
        SafetyCaseCategory.FakeListing or SafetyCaseCategory.ImageConsent or SafetyCaseCategory.BookingDispute => SafetyCasePriority.High,
        _ => SafetyCasePriority.Standard
    };
    private static decimal Percent(int numerator, int denominator) => denominator == 0 ? 0 : Math.Round(numerator * 100m / denominator, 1);
    private async Task<ProductFeedbackDto> MapProductFeedbackAsync(ProductFeedback item, CancellationToken ct)
    {
        var reporter = !item.IsAnonymous && item.ReporterUserId.HasValue ? await db.Users.Where(x => x.Id == item.ReporterUserId).Select(x => x.DisplayName).SingleOrDefaultAsync(ct) : null;
        var business = item.BusinessId.HasValue ? await db.Businesses.Where(x => x.Id == item.BusinessId).Select(x => x.TradingName).SingleOrDefaultAsync(ct) : null;
        var votes = await db.ProductFeedbackVotes.CountAsync(x => x.ProductFeedbackId == item.Id, ct);
        return MapProductFeedback(item, reporter, business, votes);
    }
    private static ProductFeedbackDto MapProductFeedback(ProductFeedback item, string? reporter, string? business, int votes) => new(item.Id, item.Kind, item.Category, item.Status,
        item.IsAnonymous, item.Details, item.SearchTerm, item.City, item.MinimumPrice, item.MaximumPrice, reporter, item.BusinessId, business, item.AdminNote,
        item.IsPublic, item.PublicTitle, item.PublicSummary, votes, item.CreatedAtUtc, item.UpdatedAtUtc);
    private static CustomerInsightBreakdownDto Dimension(string label, IEnumerable<int?> values)
    {
        var ratings = values.Where(x => x.HasValue).Select(x => x!.Value).ToArray();
        return new CustomerInsightBreakdownDto(ratings.Length == 0 ? label : $"{label} {ratings.Average():0.0}/5", ratings.Length);
    }
    private static string? Normalise(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private Task PurgeExpiredProductFeedbackAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-ProductFeedbackRetentionDays);
        return db.ProductFeedback.Where(x => (x.Status == ProductFeedbackStatus.Closed || x.Status == ProductFeedbackStatus.NotPlanned) && x.UpdatedAtUtc < cutoff)
            .ExecuteDeleteAsync(ct);
    }
    private Task PurgeExpiredPostBookingSurveysAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-PostBookingSurveyRetentionDays);
        return db.PostBookingSurveys.Where(x => x.CreatedAtUtc < cutoff).ExecuteDeleteAsync(ct);
    }
    private async Task<ProductFeedbackDto?> CreateProviderFeedbackAsync(Guid reporterId, ProductFeedbackKind kind,
        ProviderFeedbackRequest request, ProductFeedbackCategory[] categories, CancellationToken ct)
    {
        if (!categories.Contains(request.Category)) return null;
        var business = await db.Businesses.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerUserId == reporterId, ct);
        if (business is null) return null;
        await PurgeExpiredProductFeedbackAsync(ct);
        var now = DateTime.UtcNow;
        var item = new ProductFeedback
        {
            Id = Guid.NewGuid(), ReporterUserId = reporterId, BusinessId = business.Id, Kind = kind,
            Category = request.Category, Details = request.Details.Trim(), CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.ProductFeedback.Add(item);
        db.AuditLogs.Add(Audit(reporterId, kind == ProductFeedbackKind.ProviderTrend ? "ProviderTrendSubmitted" : "ProviderSuggestionSubmitted",
            "ProductFeedback", item.Id, item.Category.ToString()));
        await db.SaveChangesAsync(ct);
        return await MapProductFeedbackAsync(item, ct);
    }
    private static int SurveyVariant(Guid bookingId) => bookingId.ToByteArray()[0] % 2 + 1;
    private static PostBookingSurveyDto MapSurvey(PostBookingSurvey item) => new(item.BookingId, item.Variant, true,
        item.DiscoverySource, item.PriceExperience, item.ProviderChoiceReason, item.BookingHesitation,
        item.NextDesiredService, item.CreatedAtUtc);
    private static AuditLog Audit(Guid actorId, string action, string subjectType, Guid subjectId, string? details) =>
        new() { Id = Guid.NewGuid(), ActorUserId = actorId, Action = action, SubjectType = subjectType, SubjectId = subjectId, Details = details, OccurredAtUtc = DateTime.UtcNow };
}
