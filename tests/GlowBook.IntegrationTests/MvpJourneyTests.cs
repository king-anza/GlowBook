using System.Net.Http.Headers;
using System.Net.Http.Json;
using GlowBook.Application.Bookings;
using GlowBook.Application.Accounts;
using GlowBook.Application.Availability;
using GlowBook.Application.Catalogue;
using GlowBook.Application.Identity;
using GlowBook.Application.Professionals;
using GlowBook.Application.Reviews;
using GlowBook.Application.Operations;
using GlowBook.Application.Spaces;
using GlowBook.Application.Commercial;
using GlowBook.Application.Discovery;
using GlowBook.Domain.Bookings;
using GlowBook.Domain.Operations;
using GlowBook.Infrastructure.Operations;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Collections.Concurrent;
using GlowBook.Infrastructure.Identity;
using GlowBook.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GlowBook.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class MvpJourneyTests
{
    [Fact]
    public async Task Registration_to_completed_booking_and_review_works_against_PostgreSQL()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GLOWBOOK_TEST_CONNECTION"))) return;
        await using var factory = new PostgreSqlApplicationFactory();
        var reviewMail = new RecordingEmailClient();
        using var reviewHost = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailClient>();
                services.AddSingleton<IEmailClient>(reviewMail);
                services.AddSingleton<NotificationDispatcher>();
            });
        });
        await ResetDatabaseAsync(reviewHost.Services);
        using var client = reviewHost.CreateClient();
        var reviewConfig = reviewHost.Services.GetRequiredService<IConfiguration>();

        const string password = "ValidPass!123";
        await RegisterAsync(client, "professional@example.test", password, "Professional", true);
        await RegisterAsync(client, "customer@example.test", password, "Customer", false);
        await RegisterAsync(client, "intruder@example.test", password, "Intruder", true);
        var duplicate = await client.PostAsJsonAsync("/api/v1/auth/register/customer", new { email = "customer@example.test", password, displayName = "Duplicate", acceptTerms = true, confirmMinimumAge = true });
        var duplicateBody = await duplicate.Content.ReadAsStringAsync();
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.DoesNotContain("already", duplicateBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("exists", duplicateBody, StringComparison.OrdinalIgnoreCase);
        await ConfirmEmailsAndCreateAdminAsync(reviewHost.Services, password);

        var professionalToken = await LoginAsync(client, "professional@example.test", password);
        var customerToken = await LoginAsync(client, "customer@example.test", password);
        var adminToken = await LoginAsync(client, "admin@example.test", password);
        var intruderToken = await LoginAsync(client, "intruder@example.test", password);

        Authorize(client, professionalToken);
        var draft = await PostAsync<BusinessDto>(client, "/api/v1/professional/business", new
        {
            tradingName = "Glow API Studio", description = "", cancellationPolicy = "",
            location = new { addressLine1 = "", suburb = "", city = "", province = "", postalCode = "" },
            concurrencyToken = (Guid?)null
        });
        var incompleteReview = await client.PostAsJsonAsync("/api/v1/professional/business/submit", new { });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, incompleteReview.StatusCode);
        Assert.Contains("Complete your studio address", await incompleteReview.Content.ReadAsStringAsync());

        var complete = await client.PatchAsJsonAsync("/api/v1/professional/business", new
        {
            tradingName = "Glow API Studio", description = "Integration test studio", cancellationPolicy = "Cancel anytime", publicEmail = "studio@example.test", publicPhone = (string?)null,
            location = new { addressLine1 = "1 Main Road", addressLine2 = (string?)null, suburb = "Sandton", city = "Johannesburg", province = "Gauteng", postalCode = "2196", latitude = -26.1076, longitude = 28.0567 }, concurrencyToken = draft.ConcurrencyToken
        });
        complete.EnsureSuccessStatusCode();
        var business = (await complete.Content.ReadFromJsonAsync<BusinessDto>())!;
        var staffId = Assert.Single(business.Staff).Id;
        var assignedWorkspaceResponse = await client.PatchAsJsonAsync($"/api/v1/professional/staff/{staffId}", new
        {
            displayName = "Professional",
            biography = "Integration test professional",
            workspaceName = "Chair 1",
            acceptingBookings = true
        });
        await SuccessAsync(Task.FromResult(assignedWorkspaceResponse));
        var assignedWorkspace = await assignedWorkspaceResponse.Content.ReadFromJsonAsync<StaffDto>();
        Assert.Equal("Chair 1", assignedWorkspace!.WorkspaceName);
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+j4XcAAAAASUVORK5CYII=");
        var upload = new { content = png, altText = "Finished silk press hairstyle", displayOrder = 0, consentConfirmed = true, staffMemberId = staffId, tags = new[] { "Silk press", "Natural hair" } };
        var invalidFile = await client.PostAsJsonAsync("/api/v1/professional/portfolio-images/upload", upload with { content = "not an image"u8.ToArray() });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, invalidFile.StatusCode);
        var portfolioImage = await PostAsync<PortfolioImageDto>(client, "/api/v1/professional/portfolio-images/upload", upload);
        Assert.Equal(png, await client.GetByteArrayAsync(portfolioImage.ImageUrl));
        using (var anonymous = factory.CreateClient())
            Assert.Equal(System.Net.HttpStatusCode.NotFound, (await anonymous.GetAsync(portfolioImage.ImageUrl)).StatusCode);
        var categoryId = Guid.Parse("44444444-4444-4444-4444-000000000001");
        var service = await PostAsync<ServiceDto>(client, "/api/v1/professional/services", new { categoryId, name = "Silk press", description = "Wash and style", concurrencyToken = (Guid?)null });
        var offering = await PostAsync<OfferingDto>(client, $"/api/v1/professional/services/{service.Id}/offerings", new
        {
            staffMemberId = staffId, price = 250m, durationMinutes = 30, bufferMinutes = 0, depositAmount = 50m,
            estimatedExtras = "Extra length may affect the final price.",
            addOns = new[] { new { name = "Finishing treatment", price = 80m } }, concurrencyToken = (Guid?)null
        });
        var addOn = Assert.Single(offering.AddOns);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/professional/services/{service.Id}/activate", new { }));

        var localDate = NextWeekday(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), DayOfWeek.Monday);
        await SuccessAsync(client.PutAsJsonAsync($"/api/v1/professional/staff/{staffId}/weekly-availability", new[] { new { dayOfWeek = (int)DayOfWeek.Monday, startTime = "09:00:00", endTime = "11:00:00" } }));
        var calendar = await client.GetFromJsonAsync<ProfessionalCalendarDto>($"/api/v1/professional/calendar?from={localDate:yyyy-MM-dd}&to={localDate:yyyy-MM-dd}");
        Assert.Equal("Chair 1", Assert.Single(calendar!.Staff).WorkspaceName);
        Assert.Equal(120, Assert.Single(calendar.Days).ScheduledMinutes);
        using (var scope = reviewHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
            reviewConfig["StudioReview:ReviewerUserId"] =
                (await db.Users.SingleAsync(x => x.Email == "admin@example.test")).Id.ToString();
        }

        var submissions = await Task.WhenAll(
            client.PostAsJsonAsync("/api/v1/professional/business/submit", new { }),
            client.PostAsJsonAsync("/api/v1/professional/business/submit", new { }));
        Assert.All(submissions, x => Assert.Equal(System.Net.HttpStatusCode.NoContent, x.StatusCode));

        Authorize(client, intruderToken);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync($"/api/v1/admin/businesses/{business.Id}/approve", new { })).StatusCode);
        var unrelatedInbox = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.DoesNotContain(unrelatedInbox!.Items, x => x.EventType.StartsWith("StudioReview"));

        Authorize(client, adminToken);
        var pendingStudioReviews = await client.GetFromJsonAsync<BusinessDto[]>("/api/v1/admin/businesses/pending");
        Assert.Contains(pendingStudioReviews!, x => x.Id == business.Id);
        var adminInbox = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.Single(adminInbox!.Items, x => x.EventType == "StudioReviewAdminAlert");
        using (var scope = reviewHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
            var receipt = await db.Notifications.SingleAsync(x => x.SubjectId == business.Id && x.EventType == "StudioReviewReceipt");
            Assert.Equal(NotificationStatus.Sent, receipt.Status);
            Assert.Equal(0, receipt.AttemptCount);
        }

        reviewConfig["StudioReview:EmailEnabled"] = "true";
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/businesses/{business.Id}/reject", new { reason = "Private review note" }));
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/businesses/{business.Id}/reject", new { reason = "Duplicate" }));
        Assert.Equal(System.Net.HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync($"/api/v1/admin/businesses/{business.Id}/approve", new { })).StatusCode);
        Authorize(client, professionalToken);
        var rejected = await client.GetFromJsonAsync<BusinessDto>("/api/v1/professional/business");
        Assert.Equal("Private review note", rejected!.ReviewReason);
        await SuccessAsync(client.PostAsJsonAsync("/api/v1/professional/business/submit", new { }));
        var ownerReviewInbox = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.Equal(2, ownerReviewInbox!.Items.Count(x => x.EventType == "StudioReviewReceipt"));
        Assert.Single(ownerReviewInbox.Items, x => x.EventType == "StudioReviewRejected");

        Authorize(client, adminToken);
        using (var scope = reviewHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
            var owner = await db.Users.SingleAsync(x => x.Email == "professional@example.test");
            owner.EmailConfirmed = false;
            await db.SaveChangesAsync();
            Assert.Equal(System.Net.HttpStatusCode.Conflict,
                (await client.PostAsJsonAsync($"/api/v1/admin/businesses/{business.Id}/approve", new { })).StatusCode);
            owner.EmailConfirmed = true;
            await db.SaveChangesAsync();
        }
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/businesses/{business.Id}/approve", new { }));
        Authorize(client, professionalToken);
        Assert.Equal(System.Net.HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/v1/professional/business/submit", new { })).StatusCode);

        Guid[] reviewNotificationIds;
        using (var scope = reviewHost.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>();
            reviewNotificationIds = await db.Notifications.Where(x => x.SubjectId == business.Id
                && x.EventType.StartsWith("StudioReview")).Select(x => x.Id).ToArrayAsync();
        }
        Assert.Equal(6, reviewNotificationIds.Length);
        var dispatcher = reviewHost.Services.GetRequiredService<NotificationDispatcher>();
        await Task.WhenAll(reviewNotificationIds.SelectMany(id => new[]
        {
            dispatcher.DispatchStudioReviewAsync(id, CancellationToken.None),
            dispatcher.DispatchStudioReviewAsync(id, CancellationToken.None)
        }));
        Assert.Single(reviewMail.Messages, x => x.Recipient == "admin@example.test" && x.Subject == "Studio awaiting review");
        Assert.Single(reviewMail.Messages, x => x.Recipient == "professional@example.test" && x.Subject == "Studio submitted for review");
        Assert.Single(reviewMail.Messages, x => x.Recipient == "professional@example.test" && x.Subject == "Studio approved");
        var rejectEmail = Assert.Single(reviewMail.Messages, x => x.Recipient == "professional@example.test" && x.Subject == "Studio review needs changes");
        Assert.DoesNotContain("Private review note", rejectEmail.Body);

        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(png, await client.GetByteArrayAsync(portfolioImage.ImageUrl));
        var publicProfile = await client.GetFromJsonAsync<BusinessDetailDto>($"/api/v1/businesses/{business.Id}");
        Assert.True(publicProfile!.Trust.BusinessApproved);
        Assert.True(publicProfile.Trust.OwnerEmailVerified);
        Assert.Equal(staffId, Assert.Single(publicProfile.PortfolioImages).StaffMemberId);
        Assert.Contains("Natural hair", Assert.Single(publicProfile.PortfolioImages).Tags);
        var publicProfessional = Assert.Single(publicProfile.Staff);
        Assert.Contains("Hair", publicProfessional.Specialities);
        Assert.NotNull(publicProfessional.NextAvailableAtUtc);
        Assert.Single(publicProfessional.PortfolioImages);

        Authorize(client, customerToken);
        await SuccessAsync(client.PutAsJsonAsync($"/api/v1/safety/blocks/businesses/{business.Id}", new { }));
        var blockedBusinesses = await client.GetFromJsonAsync<List<Guid>>("/api/v1/safety/blocks/businesses");
        Assert.Contains(business.Id, blockedBusinesses!);
        var safetyCase = await PostAsync<SafetyCaseDto>(client, "/api/v1/safety/cases", new
        {
            subjectType = "Business", subjectId = business.Id, category = "FakeListing",
            details = "Please verify that this business listing represents a real operating studio."
        });
        Assert.Equal(GlowBook.Domain.Operations.SafetyCasePriority.High, safetyCase.Priority);
        var ownCases = await client.GetFromJsonAsync<List<SafetyCaseDto>>("/api/v1/safety/cases");
        Assert.Equal(GlowBook.Domain.Operations.SafetyCaseStatus.Submitted, Assert.Single(ownCases!).Status);
        await SuccessAsync(Task.FromResult(await client.DeleteAsync($"/api/v1/safety/blocks/businesses/{business.Id}")));

        client.DefaultRequestHeaders.Authorization = null;
        await SuccessAsync(client.PostAsJsonAsync("/api/v1/experience-events", new { eventType = "SearchPerformed", value = 1 }));
        await SuccessAsync(client.PostAsJsonAsync("/api/v1/experience-events", new { eventType = "SearchSucceeded", value = 1 }));

        Authorize(client, intruderToken);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/safety-cases")).StatusCode);

        Authorize(client, adminToken);
        var safetyCases = await client.GetFromJsonAsync<List<SafetyCaseDto>>("/api/v1/admin/safety-cases?status=Submitted");
        Assert.Equal(safetyCase.Id, Assert.Single(safetyCases!).Id);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/safety-cases/{safetyCase.Id}/decision", new
        {
            status = "Dismissed", resolution = "NoBreachFound", reason = "The registration and studio details were verified."
        }));
        var safetyHistory = await client.GetFromJsonAsync<List<AuditLogDto>>($"/api/v1/admin/entity-history/Business/{business.Id}");
        Assert.Contains(safetyHistory!, x => x.Action == "SafetyEnforcementUpdated");
        var experience = await client.GetFromJsonAsync<ExperienceAnalyticsDto>("/api/v1/admin/experience-analytics?periodDays=30");
        Assert.Equal(100m, experience!.SearchSuccessPercent);

        Authorize(client, professionalToken);
        var opportunity = await PostAsync<OpportunityDto>(client, "/api/v1/professional/spaces", new
        {
            workspaceType = "StylingChair", opportunityType = "ChairRental", title = "Sunny styling chair",
            description = "An equipped chair for an independent stylist.", requiredSkills = "Hair styling",
            includedAmenities = "Wash basin and Wi-Fi", houseRules = "Keep shared areas tidy", spacesAvailable = 1,
            rateAmount = 300m, ratePeriod = "Day", startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)),
            endDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)), recurring = false, bringOwnClients = true,
            approvalRequired = true, imageUrl = (string?)null,
            imageUrls = new[] { "https://example.test/chair-one.jpg", "https://example.test/chair-two.jpg" }
        });
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/professional/spaces/{opportunity.Id}/status/Published", new { }));

        var plans = await client.GetFromJsonAsync<List<PlanDto>>("/api/v1/commercial/plans");
        Assert.Equal(3, plans!.Count);
        Assert.All(plans.Where(x => !x.Available), x => Assert.Contains("no charge", x.Notice, StringComparison.OrdinalIgnoreCase));
        await SuccessAsync(client.PutAsJsonAsync("/api/v1/professional/commercial/plan-interest/Growth", new { }));
        var planInterest = await client.GetFromJsonAsync<PlanInterestDto>("/api/v1/professional/commercial/plan-interest");
        Assert.Equal(GlowBook.Domain.Commercial.CommercialPlan.Growth, planInterest!.Plan);

        Authorize(client, adminToken);
        var starts = DateTime.UtcNow.AddMinutes(-5);
        var ends = DateTime.UtcNow.AddDays(14);
        var salonPlacement = await PostAsync<PlacementDto>(client, "/api/v1/admin/featured-placements", new { targetType = "Business", targetId = business.Id, label = "Featured preview", startsAtUtc = starts, endsAtUtc = ends, priority = 5, previewMonthlyPrice = 149m });
        var spacePlacement = await PostAsync<PlacementDto>(client, "/api/v1/admin/featured-placements", new { targetType = "WorkspaceOpportunity", targetId = opportunity.Id, label = "Workspace spotlight", startsAtUtc = starts, endsAtUtc = ends, priority = 5, previewMonthlyPrice = 99m });
        Assert.True(salonPlacement.IsCurrentlyFeatured);
        Assert.True(spacePlacement.IsCurrentlyFeatured);
        var curatedCollection = await PostAsync<CuratedCollectionDto>(client, "/api/v1/admin/discovery-collections", new { title = "Summer glow", description = "Seasonal approved salons", startsAtUtc = starts, endsAtUtc = ends, businessIds = new[] { business.Id } });
        Assert.True(curatedCollection.IsActive);

        client.DefaultRequestHeaders.Authorization = null;
        var opportunities = await client.GetFromJsonAsync<List<OpportunityDto>>("/api/v1/spaces?latitude=-26.10&longitude=28.05");
        var discoveredOpportunity = Assert.Single(opportunities!);
        Assert.True(discoveredOpportunity.IsVerifiedParty);
        Assert.True(discoveredOpportunity.IsUrgent);
        Assert.NotNull(discoveredOpportunity.DistanceKm);
        Assert.Equal(2, discoveredOpportunity.ImageUrls.Count);
        Assert.True(discoveredOpportunity.IsFeatured);
        Assert.Equal("Workspace spotlight", discoveredOpportunity.FeaturedLabel);

        Authorize(client, intruderToken);
        var spaceProfile = await client.PutAsJsonAsync("/api/v1/professional/space-profile", new
        {
            summary = "Independent stylist building a loyal client base.", skills = "Hair styling, braiding",
            availability = "Weekdays and Saturdays", availableFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            portfolioUrl = "https://example.test/portfolio", preferredCities = new[] { "Johannesburg" },
            preferredOpportunityTypes = new[] { "ChairRental" }, matchingAlertsEnabled = true
        });
        await SuccessAsync(Task.FromResult(spaceProfile));
        var matches = await client.GetFromJsonAsync<List<MatchedOpportunityDto>>("/api/v1/professional/spaces/matches");
        Assert.Contains(matches!, x => x.Opportunity.Id == opportunity.Id && x.MatchReasons.Count > 0);
        await SuccessAsync(client.PutAsJsonAsync($"/api/v1/professional/spaces/{opportunity.Id}/saved", new { }));
        var saved = await client.GetFromJsonAsync<List<OpportunityDto>>("/api/v1/professional/spaces/saved");
        Assert.True(Assert.Single(saved!).IsSaved);
        var application = await PostAsync<ApplicationDto>(client, $"/api/v1/professional/spaces/{opportunity.Id}/applications", new { message = "I am an experienced stylist seeking a welcoming workspace.", portfolioUrl = "https://example.test/portfolio" });
        Assert.Equal(GlowBook.Domain.Spaces.ApplicationStatus.Submitted, application.Status);
        Assert.Null(application.ApplicantEmail);
        Assert.Equal("Hair styling, braiding", application.Skills);
        Assert.Single(application.Timeline);
        Assert.Equal(System.Net.HttpStatusCode.Accepted, (await client.PostAsJsonAsync($"/api/v1/professional/spaces/{opportunity.Id}/reports", new { reason = "Misleading", details = "Please verify the stated equipment." })).StatusCode);

        Authorize(client, adminToken);
        var spaceReports = await client.GetFromJsonAsync<List<OpportunityReportDto>>("/api/v1/admin/space-reports");
        Assert.Equal("Sunny styling chair", Assert.Single(spaceReports!).OpportunityTitle);

        Authorize(client, professionalToken);
        var ownerNotifications = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        var applicationNotice = Assert.Single(ownerNotifications!.Items, x => x.EventType == "ApplicationReceived");
        Assert.Equal($"/professional/spaces?application={application.Id}", applicationNotice.ActionUrl);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/notifications/{applicationNotice.Id}/read", new { }));
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/professional/space-applications/{application.Id}/viewed", new { }));
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/professional/space-applications/{application.Id}/Accepted", new { }));
        var acceptedApplicationsResponse = await client.GetAsync("/api/v1/professional/space-applications/received");
        await SuccessAsync(Task.FromResult(acceptedApplicationsResponse));
        var acceptedApplications = await acceptedApplicationsResponse.Content.ReadFromJsonAsync<List<ApplicationDto>>();
        var acceptedApplication = Assert.Single(acceptedApplications!, x => x.Id == application.Id);
        Assert.Equal("intruder@example.test", acceptedApplication.ApplicantEmail);
        Assert.Equal(3, acceptedApplication.Timeline.Count);

        Authorize(client, intruderToken);
        var applicantNotifications = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.Contains(applicantNotifications!.Items, x => x.EventType == "ApplicationAccepted" && x.ActionUrl == $"/spaces?opportunity={opportunity.Id}");
        var preferences = await client.PutAsJsonAsync("/api/v1/notifications/preferences", new { bookingPush = false, applicationPush = true, accountPush = false, reminderPush = true, reminderEmail = false, reminderHoursBefore = 48, emailFallback = true });
        await SuccessAsync(Task.FromResult(preferences));
        var savedPreferences = await preferences.Content.ReadFromJsonAsync<NotificationPreferenceDto>();
        Assert.False(savedPreferences!.ReminderEmail);
        Assert.Equal(48, savedPreferences.ReminderHoursBefore);
        var registeredDevice = await PostAsync<PushDeviceDto>(client, "/api/v1/notifications/devices", new { token = "integration-device-token", platform = "android" });
        Assert.Equal("android", registeredDevice.Platform);
        await SuccessAsync(Task.FromResult(await client.DeleteAsync($"/api/v1/notifications/devices/{registeredDevice.Id}")));

        client.DefaultRequestHeaders.Authorization = null;
        var discovered = await client.GetFromJsonAsync<PagedBusinesses>($"/api/v1/businesses?search=Glow%20API&categoryId={categoryId}&province=Gauteng&page=1&pageSize=20");
        Assert.NotNull(discovered);
        var discoveredBusiness = Assert.Single(discovered.Items);
        Assert.True(discoveredBusiness.IsFeatured);
        Assert.Equal("Featured preview", discoveredBusiness.FeaturedLabel);
        Assert.Equal(0, discoveredBusiness.AverageRating);
        Assert.Equal(0, discoveredBusiness.ReviewCount);
        var collections = await client.GetFromJsonAsync<List<DiscoveryCollectionDto>>("/api/v1/discovery/collections");
        Assert.Contains(collections!, x => x.Slug == curatedCollection.Slug && x.Items.Any(item => item.Id == business.Id));
        var outsidePriceRange = await client.GetFromJsonAsync<PagedBusinesses>($"/api/v1/businesses?minPrice=300&maxPrice=500&page=1&pageSize=20");
        Assert.NotNull(outsidePriceRange);
        Assert.Equal(0, outsidePriceRange.TotalCount);
        var slots = await client.GetFromJsonAsync<List<Slot>>($"/api/v1/staff/{staffId}/availability?offeringId={offering.Id}&from={localDate:yyyy-MM-dd}&to={localDate:yyyy-MM-dd}");
        Assert.NotNull(slots); Assert.True(slots.Count >= 2);
        var bookingOptions = await client.GetFromJsonAsync<BookingOptionsDto>($"/api/v1/offerings/{offering.Id}/booking-options?from={localDate:yyyy-MM-dd}");
        Assert.Equal("Africa/Johannesburg", bookingOptions!.TimeZone);
        Assert.Equal("Cancel anytime", bookingOptions.CancellationPolicy);
        var bookingOption = Assert.Single(bookingOptions.Professionals);
        Assert.Equal(staffId, bookingOption.StaffId);
        Assert.NotNull(bookingOption.EarliestStartUtc);
        Assert.Equal(250m, bookingOption.BasePrice);
        Assert.Equal(50m, bookingOption.DepositAmount);
        Assert.Equal(addOn.Id, Assert.Single(bookingOption.AddOns).Id);

        Authorize(client, customerToken);
        await SuccessAsync(client.PutAsJsonAsync($"/api/v1/discovery/saved/{business.Id}", new { }));
        var savedBusinesses = await client.GetFromJsonAsync<List<Guid>>("/api/v1/discovery/saved");
        Assert.Equal(business.Id, Assert.Single(savedBusinesses!));
        await SuccessAsync(client.PutAsJsonAsync($"/api/v1/discovery/recent/{business.Id}", new { }));
        var recentBusinesses = await client.GetFromJsonAsync<List<BusinessSummaryDto>>("/api/v1/discovery/recent");
        Assert.Equal(business.Id, Assert.Single(recentBusinesses!).Id);
        await SuccessAsync(client.PutAsJsonAsync("/api/v1/commercial/concept-interests/Loyalty", new { }));
        await SuccessAsync(client.PutAsJsonAsync("/api/v1/commercial/concept-interests/Loyalty", new { }));
        var conceptInterests = await client.GetFromJsonAsync<List<GlowBook.Domain.Commercial.CommercialConcept>>("/api/v1/commercial/concept-interests");
        Assert.Equal(GlowBook.Domain.Commercial.CommercialConcept.Loyalty, Assert.Single(conceptInterests!));
        var first = await PostAsync<BookingDto>(client, "/api/v1/bookings", new { offeringId = offering.Id, startUtc = slots[0].StartUtc, idempotencyKey = "journey-complete", notes = "Please avoid scented products.", addOnIds = new[] { addOn.Id } });
        Assert.Equal(330m, first.EstimatedTotal);
        Assert.Equal(80m, first.AddOnsTotal);
        Assert.Single(first.AddOns);
        Assert.Contains(first.Timeline, item => item.Label == "Requested" && item.IsCurrent);
        var calendarResponse = await client.GetAsync($"/api/v1/bookings/{first.Id}/calendar.ics");
        await SuccessAsync(Task.FromResult(calendarResponse));
        var calendarBody = await calendarResponse.Content.ReadAsStringAsync();
        Assert.Contains("BEGIN:VCALENDAR", calendarBody);
        Assert.Contains($"UID:{first.Id}@glowbylunamay.co.za", calendarBody);
        Assert.Contains("X-WR-TIMEZONE:Africa/Johannesburg", calendarBody);
        Authorize(client, professionalToken);
        var conflictingBlock = await client.PostAsJsonAsync($"/api/v1/professional/staff/{staffId}/blocked-times", new { startUtc = first.StartUtc, endUtc = first.EndUtc, reason = "Training" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, conflictingBlock.StatusCode);
        var initialProfessionalBookings = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/professional/bookings");
        var pending = Assert.Single(initialProfessionalBookings!, x => x.Id == first.Id);
        Assert.Equal(first.ConcurrencyToken, pending.ConcurrencyToken);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/professional/bookings/{first.Id}/confirm", new { reason = (string?)null, concurrencyToken = pending.ConcurrencyToken }));
        var professionalBookings = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/professional/bookings");
        var confirmed = Assert.Single(professionalBookings!, x => x.Id == first.Id);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/professional/bookings/{first.Id}/complete", new { reason = (string?)null, concurrencyToken = confirmed.ConcurrencyToken }));
        var insights = await client.GetFromJsonAsync<ProfessionalInsightsDto>("/api/v1/professional/insights?periodDays=30");
        Assert.NotNull(insights);
        Assert.False(insights.CustomerPrivacyThresholdMet);
        Assert.Null(insights.RepeatCustomerCount);
        var providerSuggestion = await PostAsync<ProductFeedbackDto>(client, "/api/v1/professional/feedback/suggestions", new
        {
            category = "Calendar", details = "Please add a reusable setup buffer for complex colour appointments."
        });
        Assert.Equal(ProductFeedbackKind.ProviderSuggestion, providerSuggestion.Kind);
        Assert.Equal(business.Id, providerSuggestion.BusinessId);
        var providerTrend = await PostAsync<ProductFeedbackDto>(client, "/api/v1/professional/feedback/trends", new
        {
            category = "SeasonalChange", details = "Graduation makeup enquiries are starting earlier than they did last year."
        });
        Assert.Equal(ProductFeedbackKind.ProviderTrend, providerTrend.Kind);

        Authorize(client, customerToken);
        var surveys = await client.GetFromJsonAsync<List<PostBookingSurveyDto>>("/api/v1/bookings/surveys");
        var surveyInvitation = Assert.Single(surveys!, x => x.BookingId == first.Id);
        Assert.False(surveyInvitation.Submitted);
        var survey = await PostAsync<PostBookingSurveyDto>(client, $"/api/v1/bookings/{first.Id}/survey", new
        {
            variant = surveyInvitation.Variant,
            discoverySource = surveyInvitation.Variant == 1 ? "Google" : null,
            priceExperience = surveyInvitation.Variant == 2 ? "AsExpected" : null,
            providerChoiceReason = surveyInvitation.Variant == 1 ? "StyleOrPortfolio" : null,
            bookingHesitation = surveyInvitation.Variant == 2 ? "None" : null,
            nextDesiredService = "Gel manicure"
        });
        Assert.True(survey.Submitted);
        var review = await PostAsync<ReviewDto>(client, $"/api/v1/bookings/{first.Id}/review", new
        {
            rating = 5, comment = "Excellent service", resultRating = 5, professionalismRating = 5,
            punctualityRating = 4, cleanlinessRating = 5, valueRating = 5, communicationRating = 5,
            photoAccuracyRating = 5, wouldBookAgain = true, concurrencyToken = (Guid?)null
        });
        Assert.Equal(5, review.Rating);
        Assert.Equal(4, review.Breakdown.Punctuality);
        Assert.True(review.WouldBookAgain);
        var suggestion = await PostAsync<ProductFeedbackDto>(client, "/api/v1/feedback/suggestions", new
        {
            category = "Feature", details = "Please add clearer preparation guidance before appointments.", anonymous = false
        });
        Assert.Equal(ProductFeedbackKind.Suggestion, suggestion.Kind);
        var searchGap = await PostAsync<ProductFeedbackDto>(client, "/api/v1/feedback/search-gaps", new
        {
            category = "Specialist", details = "I could not find a loc specialist with weekend availability.",
            searchTerm = "starter locs", city = "Gqeberha", minimumPrice = 200m, maximumPrice = 800m
        });
        Assert.True(searchGap.IsAnonymous);

        Authorize(client, adminToken);
        var productFeedback = await client.GetFromJsonAsync<List<ProductFeedbackDto>>("/api/v1/admin/product-feedback");
        Assert.Contains(productFeedback!, x => x.Id == suggestion.Id && x.ReporterDisplayName == "Customer");
        Assert.Contains(productFeedback!, x => x.Id == searchGap.Id && x.ReporterDisplayName is null);
        Assert.Contains(productFeedback!, x => x.Id == providerSuggestion.Id && x.BusinessName == business.TradingName);
        Assert.Contains(productFeedback!, x => x.Id == providerTrend.Id && x.BusinessName == business.TradingName);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/product-feedback/{suggestion.Id}/decision", new
        {
            status = "Researching", note = "Assess this pattern with preparation-related support contacts.", isPublic = true,
            publicTitle = "Clearer appointment preparation", publicSummary = "Provide clearer, timely preparation guidance before an appointment."
        }));
        var customerInsights = await client.GetFromJsonAsync<CustomerInsightsDto>("/api/v1/admin/customer-insights?periodDays=90");
        Assert.NotNull(customerInsights);
        Assert.True(customerInsights.RatingCount >= 1);
        Assert.True(customerInsights.Suggestions >= 2);
        var backlogItem = await PostAsync<InsightBacklogItemDto>(client, "/api/v1/admin/insight-backlog", new
        {
            sourceFeedbackId = suggestion.Id, title = "Improve appointment preparation guidance",
            evidence = "A verified customer suggestion and related support pattern identify unclear preparation steps.",
            frequency = 2, affectedSegment = "Customers booking preparation-sensitive services",
            businessValue = "Reduces avoidable appointment friction and provider rework.", effort = "Small",
            privacySafetyAssessment = "Use generic service guidance only; do not expose health details or individual booking notes."
        });
        Assert.Equal(suggestion.Id, backlogItem.SourceFeedbackId);
        Assert.Contains((await client.GetFromJsonAsync<List<InsightBacklogItemDto>>("/api/v1/admin/insight-backlog"))!, x => x.Id == backlogItem.Id);
        var moderationReviews = await client.GetFromJsonAsync<List<AdminReviewDto>>("/api/v1/admin/reviews");
        Assert.Contains(moderationReviews!, x => x.Id == review.Id && x.Status == "Active");
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/reviews/{review.Id}/hide", new { }));
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/reviews/{review.Id}/restore", new { }));
        var moderationImages = await client.GetFromJsonAsync<List<AdminPortfolioImageDto>>("/api/v1/admin/portfolio-images");
        Assert.Contains(moderationImages!, x => x.Id == portfolioImage.Id && x.Status == GlowBook.Domain.Professionals.PortfolioImageStatus.Active);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/portfolio-images/{portfolioImage.Id}/hide", new { }));
        Assert.Equal(png, await client.GetByteArrayAsync(portfolioImage.ImageUrl));
        using (var anonymous = factory.CreateClient())
            Assert.Equal(System.Net.HttpStatusCode.NotFound, (await anonymous.GetAsync(portfolioImage.ImageUrl)).StatusCode);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/admin/portfolio-images/{portfolioImage.Id}/restore", new { }));

        Authorize(client, customerToken);
        var proposals = await client.GetFromJsonAsync<List<ProductProposalDto>>("/api/v1/feedback/proposals");
        var proposal = Assert.Single(proposals!, x => x.Id == suggestion.Id);
        Assert.Equal(ProductFeedbackStatus.Researching, proposal.Status);
        await SuccessAsync(client.PutAsJsonAsync($"/api/v1/feedback/proposals/{suggestion.Id}/vote", new { }));
        proposals = await client.GetFromJsonAsync<List<ProductProposalDto>>("/api/v1/feedback/proposals");
        proposal = Assert.Single(proposals!, x => x.Id == suggestion.Id);
        Assert.True(proposal.HasVoted);
        Assert.Equal(1, proposal.VoteCount);
        var second = await PostAsync<BookingDto>(client, "/api/v1/bookings", new { offeringId = offering.Id, startUtc = slots[1].StartUtc, idempotencyKey = "journey-cancel", notes = (string?)null });
        Authorize(client, intruderToken);
        var waitlist = await PostAsync<WaitlistDto>(client, "/api/v1/bookings/waitlist", new { offeringId = offering.Id, fromDate = localDate, toDate = localDate });
        Assert.Equal(GlowBook.Domain.Bookings.WaitlistStatus.Active, waitlist.Status);
        var forbiddenCustomerAction = await client.PostAsJsonAsync($"/api/v1/bookings/{second.Id}/cancel", new { reason = "Not mine", concurrencyToken = second.ConcurrencyToken });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, forbiddenCustomerAction.StatusCode);
        var forbiddenProfessionalAction = await client.PostAsJsonAsync($"/api/v1/professional/bookings/{second.Id}/confirm", new { reason = "Not my business", concurrencyToken = second.ConcurrencyToken });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, forbiddenProfessionalAction.StatusCode);
        Authorize(client, customerToken);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/bookings/{second.Id}/reschedule", new { startUtc = slots[0].StartUtc, concurrencyToken = second.ConcurrencyToken }));
        var rescheduledBookings = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/bookings");
        var rescheduled = Assert.Single(rescheduledBookings!, x => x.Id == second.Id);
        Assert.Equal(slots[0].StartUtc, rescheduled.StartUtc);
        Assert.Equal(GlowBook.Domain.Bookings.BookingStatus.Pending, rescheduled.Status);
        await SuccessAsync(client.PostAsJsonAsync($"/api/v1/bookings/{second.Id}/cancel", new { reason = "Plans changed", concurrencyToken = rescheduled.ConcurrencyToken }));
        Authorize(client, intruderToken);
        var waitlistAfterOpening = await client.GetFromJsonAsync<List<WaitlistDto>>("/api/v1/bookings/waitlist");
        Assert.Equal(GlowBook.Domain.Bookings.WaitlistStatus.Notified, Assert.Single(waitlistAfterOpening!).Status);
        var openingNotifications = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.Contains(openingNotifications!.Items, x => x.EventType == "WaitlistOpening" && x.ActionUrl.Contains(waitlist.Id.ToString()));
        // A professional-only account must be able to book as a customer without accessing another studio's private data.
        var personalAppointment = await PostAsync<BookingDto>(client, "/api/v1/bookings", new
        {
            offeringId = offering.Id, startUtc = slots[1].StartUtc, idempotencyKey = "professional-personal-booking"
        });
        Assert.Equal(BookingStatus.Pending, personalAppointment.Status);
        var personalBookings = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/bookings");
        Assert.Equal(personalAppointment.Id, Assert.Single(personalBookings!).Id);
        var unrelatedStudioBookings = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/professional/bookings");
        Assert.DoesNotContain(unrelatedStudioBookings!, x => x.Id == personalAppointment.Id);
        var noStudio = await client.GetFromJsonAsync<ProfessionalDashboardDto>("/api/v1/professional/dashboard");
        Assert.Equal("NotStarted", noStudio!.ApprovalStatus);
        Assert.Null(noStudio.StudioName);
        Authorize(client, professionalToken);
        var receivedAppointments = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/professional/bookings");
        Assert.Contains(receivedAppointments!, x => x.Id == personalAppointment.Id && x.Status == BookingStatus.Pending);
        var studioDashboard = await client.GetFromJsonAsync<ProfessionalDashboardDto>("/api/v1/professional/dashboard");
        Assert.Equal(business.TradingName, studioDashboard!.StudioName);
        Assert.Equal(1, studioDashboard.PendingBookingCount);
        var studioNotices = await client.GetFromJsonAsync<NotificationPage>("/api/v1/notifications");
        Assert.Contains(studioNotices!.Items, x => x.EventType == "BookingCreated" && x.ActionUrl == $"/professional/bookings?booking={personalAppointment.Id}");

        Authorize(client, customerToken);
        var customerBookings = await client.GetFromJsonAsync<List<BookingDto>>("/api/v1/bookings");
        Assert.Contains(customerBookings!, x => x.Id == second.Id && x.Status == BookingStatus.Cancelled);

        var accountData = await client.GetFromJsonAsync<AccountDataDto>("/api/v1/me/data");
        Assert.NotNull(accountData);
        Assert.Equal(2, accountData.Bookings.Count);
        var correction = await client.PatchAsJsonAsync("/api/v1/me", new { email = "customer@example.test", displayName = "Corrected Customer", marketingConsent = true });
        await SuccessAsync(Task.FromResult(correction));
        Assert.Equal(System.Net.HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/me")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/bookings")).StatusCode);
    }

    private static async Task ResetDatabaseAsync(IServiceProvider services) { await using var scope = services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<GlowBookDbContext>(); await db.Database.EnsureDeletedAsync(); await db.Database.MigrateAsync(); }
    private static async Task RegisterAsync(HttpClient client, string email, string password, string name, bool professional) { var response = await client.PostAsJsonAsync($"/api/v1/auth/register/{(professional ? "professional" : "customer")}", new { email, password, displayName = name, acceptTerms = true, confirmMinimumAge = true }); await SuccessAsync(Task.FromResult(response)); }
    private static async Task ConfirmEmailsAndCreateAdminAsync(IServiceProvider services, string password) { await using var scope = services.CreateAsyncScope(); var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); foreach (var email in new[] { "professional@example.test", "customer@example.test", "intruder@example.test" }) { var user = await users.FindByEmailAsync(email); Assert.NotNull(user); user.EmailConfirmed = true; Assert.True((await users.UpdateAsync(user)).Succeeded); } var admin = new ApplicationUser { Id = Guid.NewGuid(), UserName = "admin@example.test", Email = "admin@example.test", EmailConfirmed = true, DisplayName = "Admin", AccountStatus = "Active", TermsVersion = "test", TermsAcceptedAtUtc = DateTime.UtcNow, PrivacyNoticeVersion = "test", PrivacyNoticeAcceptedAtUtc = DateTime.UtcNow, CreatedAtUtc = DateTime.UtcNow }; Assert.True((await users.CreateAsync(admin, password)).Succeeded); Assert.True((await users.AddToRoleAsync(admin, "Admin")).Succeeded); }
    private static async Task<string> LoginAsync(HttpClient client, string email, string password) { var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password }); await SuccessAsync(Task.FromResult(response)); return (await response.Content.ReadFromJsonAsync<AuthTokens>())!.AccessToken; }
    private static void Authorize(HttpClient client, string token) => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    private static async Task<T> PostAsync<T>(HttpClient client, string path, object body) { var response = await client.PostAsJsonAsync(path, body); await SuccessAsync(Task.FromResult(response)); return (await response.Content.ReadFromJsonAsync<T>())!; }
    private static async Task SuccessAsync(Task<HttpResponseMessage> responseTask) { var response = await responseTask; var body = await response.Content.ReadAsStringAsync(); Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {response.ReasonPhrase}: {body}"); }
    private static DateOnly NextWeekday(DateOnly date, DayOfWeek day) { while (date.DayOfWeek != day) date = date.AddDays(1); return date; }
    private sealed record Slot(DateTime StartUtc, DateTime EndUtc);
    private sealed record PagedBusinesses(int TotalCount, IReadOnlyCollection<BusinessSummary> Items);
    private sealed record BusinessSummary(decimal AverageRating, int ReviewCount, bool IsFeatured, string? FeaturedLabel);

    private sealed class RecordingEmailClient : IEmailClient
    {
        public ConcurrentQueue<(string Recipient, string Subject, string Body)> Messages { get; } = new();
        public Task<bool> SendAsync(string destination, string subject, string body, CancellationToken ct)
        {
            Messages.Enqueue((destination, subject, body));
            return Task.FromResult(true);
        }
    }

}
