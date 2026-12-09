using GlowBook.Infrastructure.Identity;
using GlowBook.Domain.Professionals;
using GlowBook.Domain.Catalogue;
using GlowBook.Domain.Availability;
using GlowBook.Domain.Bookings;
using GlowBook.Domain.Reviews;
using GlowBook.Domain.Operations;
using GlowBook.Domain.Spaces;
using GlowBook.Domain.Commercial;
using GlowBook.Domain.Discovery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GlowBook.Infrastructure.Persistence;

public sealed class GlowBookDbContext(DbContextOptions<GlowBookDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<BusinessLocation> BusinessLocations => Set<BusinessLocation>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<PortfolioImage> PortfolioImages => Set<PortfolioImage>();
    public DbSet<PortfolioImageFile> PortfolioImageFiles => Set<PortfolioImageFile>();
    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceOffering> ServiceOfferings => Set<ServiceOffering>();
    public DbSet<ServiceAddOn> ServiceAddOns => Set<ServiceAddOn>();
    public DbSet<WeeklyAvailability> WeeklyAvailabilities => Set<WeeklyAvailability>();
    public DbSet<AvailabilityException> AvailabilityExceptions => Set<AvailabilityException>();
    public DbSet<BlockedTime> BlockedTimes => Set<BlockedTime>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingStatusHistory> BookingStatusHistory => Set<BookingStatusHistory>();
    public DbSet<BookingRescheduleHistory> BookingRescheduleHistory => Set<BookingRescheduleHistory>();
    public DbSet<BookingWaitlistEntry> BookingWaitlistEntries => Set<BookingWaitlistEntry>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<PushDevice> PushDevices => Set<PushDevice>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SafetyCase> SafetyCases => Set<SafetyCase>();
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<ExperienceEvent> ExperienceEvents => Set<ExperienceEvent>();
    public DbSet<ProductFeedback> ProductFeedback => Set<ProductFeedback>();
    public DbSet<ProductFeedbackVote> ProductFeedbackVotes => Set<ProductFeedbackVote>();
    public DbSet<InsightBacklogItem> InsightBacklogItems => Set<InsightBacklogItem>();
    public DbSet<PostBookingSurvey> PostBookingSurveys => Set<PostBookingSurvey>();
    public DbSet<WorkspaceOpportunity> WorkspaceOpportunities => Set<WorkspaceOpportunity>();
    public DbSet<WorkspaceApplication> WorkspaceApplications => Set<WorkspaceApplication>();
    public DbSet<WorkspaceApplicantProfile> WorkspaceApplicantProfiles => Set<WorkspaceApplicantProfile>();
    public DbSet<WorkspaceApplicationStatusHistory> WorkspaceApplicationStatusHistory => Set<WorkspaceApplicationStatusHistory>();
    public DbSet<SavedWorkspaceOpportunity> SavedWorkspaceOpportunities => Set<SavedWorkspaceOpportunity>();
    public DbSet<WorkspaceOpportunityReport> WorkspaceOpportunityReports => Set<WorkspaceOpportunityReport>();
    public DbSet<FeaturedPlacement> FeaturedPlacements => Set<FeaturedPlacement>();
    public DbSet<PlanInterest> PlanInterests => Set<PlanInterest>();
    public DbSet<ConceptInterest> ConceptInterests => Set<ConceptInterest>();
    public DbSet<SavedBusiness> SavedBusinesses => Set<SavedBusiness>();
    public DbSet<RecentlyViewedBusiness> RecentlyViewedBusinesses => Set<RecentlyViewedBusiness>();
    public DbSet<CuratedDiscoveryCollection> CuratedDiscoveryCollections => Set<CuratedDiscoveryCollection>();
    public DbSet<CuratedDiscoveryCollectionBusiness> CuratedDiscoveryCollectionBusinesses => Set<CuratedDiscoveryCollectionBusiness>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        var customerRoleId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var professionalRoleId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var adminRoleId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        builder.Entity<IdentityRole<Guid>>().HasData(
            new IdentityRole<Guid> { Id = customerRoleId, Name = "Customer", NormalizedName = "CUSTOMER", ConcurrencyStamp = "customer-role-v1" },
            new IdentityRole<Guid> { Id = professionalRoleId, Name = "Professional", NormalizedName = "PROFESSIONAL", ConcurrencyStamp = "professional-role-v1" },
            new IdentityRole<Guid> { Id = adminRoleId, Name = "Admin", NormalizedName = "ADMIN", ConcurrencyStamp = "admin-role-v1" });
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.AccountStatus).HasMaxLength(30).IsRequired();
            entity.Property(x => x.TermsVersion).HasMaxLength(30).IsRequired();
            entity.Property(x => x.PrivacyNoticeVersion).HasMaxLength(30).IsRequired();
        });
        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.RevocationReason).HasMaxLength(100);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.ExpiresAtUtc });
            entity.HasOne(x => x.User).WithMany(x => x.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<Business>(entity =>
        {
            entity.Property(x => x.TradingName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.CancellationPolicy).HasMaxLength(2000);
            entity.Property(x => x.PublicEmail).HasMaxLength(256);
            entity.Property(x => x.PublicPhone).HasMaxLength(30);
            entity.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.ConcurrencyToken).IsConcurrencyToken();
            entity.HasIndex(x => x.OwnerUserId).IsUnique();
            entity.HasOne<ApplicationUser>().WithOne().HasForeignKey<Business>(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BusinessLocation>(entity =>
        {
            entity.Property(x => x.AddressLine1).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Province).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Latitude);
            entity.Property(x => x.Longitude);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_BusinessLocation_Latitude", "\"Latitude\" IS NULL OR \"Latitude\" BETWEEN -90 AND 90");
                table.HasCheckConstraint("CK_BusinessLocation_Longitude", "\"Longitude\" IS NULL OR \"Longitude\" BETWEEN -180 AND 180");
            });
            entity.HasIndex(x => x.BusinessId).HasFilter("\"IsPrimary\" = true").IsUnique();
            entity.HasOne(x => x.Business).WithMany(x => x.Locations).HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<StaffMember>(entity =>
        {
            entity.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Biography).HasMaxLength(1000);
            entity.Property(x => x.WorkspaceName).HasMaxLength(100);
            entity.HasOne(x => x.Business).WithMany(x => x.Staff).HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<PortfolioImage>(entity =>
        {
            entity.Property(x => x.ImageUrl).HasMaxLength(2048).IsRequired(); entity.Property(x => x.AltText).HasMaxLength(200).IsRequired(); entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.Tags).HasColumnType("text[]");
            entity.HasIndex(x => new { x.BusinessId, x.DisplayOrder }).IsUnique();
            entity.HasOne(x => x.Business).WithMany(x => x.PortfolioImages).HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<PortfolioImageFile>(entity =>
        {
            entity.HasKey(x => x.PortfolioImageId);
            entity.Property(x => x.ContentType).HasMaxLength(20);
            entity.HasOne(x => x.Image).WithOne().HasForeignKey<PortfolioImageFile>(x => x.PortfolioImageId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ServiceCategory>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired(); entity.Property(x => x.Slug).HasMaxLength(100).IsRequired(); entity.HasIndex(x => x.Slug).IsUnique();
            var names = new[] { "Hair", "Barbering", "Nails", "Makeup", "Skincare and Facials", "Eyebrows and Lashes", "Hair Removal", "Massage and Body Treatments", "Bridal and Special Occasion", "Other Beauty Services" };
            entity.HasData(names.Select((name, i) => new ServiceCategory { Id = Guid.Parse($"44444444-4444-4444-4444-{i + 1:000000000000}"), Name = name, Slug = name.ToLowerInvariant().Replace(" and ", "-").Replace(" ", "-"), DisplayOrder = i + 1, IsActive = true }));
        });
        builder.Entity<Service>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired(); entity.Property(x => x.Description).HasMaxLength(2000); entity.Property(x => x.ConcurrencyToken).IsConcurrencyToken();
            entity.HasIndex(x => new { x.BusinessId, x.Name }); entity.HasOne(x => x.Business).WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Restrict); entity.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ServiceOffering>(entity =>
        {
            entity.Property(x => x.Price).HasPrecision(10, 2); entity.Property(x => x.DepositAmount).HasPrecision(10, 2); entity.Property(x => x.EstimatedExtras).HasMaxLength(500); entity.Property(x => x.ConcurrencyToken).IsConcurrencyToken();
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_ServiceOffering_Price", "\"Price\" >= 0 AND \"Price\" <= 999999.99");
                table.HasCheckConstraint("CK_ServiceOffering_Duration", "\"DurationMinutes\" BETWEEN 5 AND 720 AND \"DurationMinutes\" % 5 = 0");
                table.HasCheckConstraint("CK_ServiceOffering_Buffer", "\"BufferMinutes\" BETWEEN 0 AND 180 AND \"BufferMinutes\" % 5 = 0");
            });
            entity.HasIndex(x => new { x.ServiceId, x.StaffMemberId, x.BusinessLocationId }).IsUnique();
            entity.HasOne(x => x.Service).WithMany(x => x.Offerings).HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.BusinessLocation).WithMany().HasForeignKey(x => x.BusinessLocationId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ServiceAddOn>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired(); entity.Property(x => x.Price).HasPrecision(10, 2);
            entity.HasIndex(x => new { x.ServiceOfferingId, x.DisplayOrder }).IsUnique();
            entity.HasOne(x => x.ServiceOffering).WithMany(x => x.AddOns).HasForeignKey(x => x.ServiceOfferingId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<WeeklyAvailability>(entity =>
        {
            entity.HasIndex(x => new { x.StaffMemberId, x.DayOfWeek, x.StartTime }).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint("CK_WeeklyAvailability_Time", "\"StartTime\" < \"EndTime\""));
            entity.HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<AvailabilityException>(entity =>
        {
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.Reason).HasMaxLength(300);
            entity.HasIndex(x => new { x.StaffMemberId, x.Date });
            entity.HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<BlockedTime>(entity =>
        {
            entity.Property(x => x.Reason).HasMaxLength(300); entity.HasIndex(x => new { x.StaffMemberId, x.StartUtc });
            entity.ToTable(table => table.HasCheckConstraint("CK_BlockedTime_Range", "\"StartUtc\" < \"EndUtc\""));
            entity.HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<Booking>(entity =>
        {
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.ServiceNameSnapshot).HasMaxLength(150); entity.Property(x => x.PriceSnapshot).HasPrecision(10, 2); entity.Property(x => x.AddOnsSnapshot).HasColumnType("text[]"); entity.Property(x => x.AddOnsTotalSnapshot).HasPrecision(10, 2); entity.Property(x => x.EstimatedTotalSnapshot).HasPrecision(10, 2); entity.Property(x => x.DepositAmountSnapshot).HasPrecision(10, 2); entity.Property(x => x.EstimatedExtrasSnapshot).HasMaxLength(500); entity.Property(x => x.CustomerNotes).HasMaxLength(500); entity.Property(x => x.IdempotencyKey).HasMaxLength(100); entity.Property(x => x.ConcurrencyToken).IsConcurrencyToken();
            entity.HasIndex(x => new { x.CustomerUserId, x.IdempotencyKey }).IsUnique(); entity.HasIndex(x => new { x.StaffMemberId, x.StartUtc, x.EndUtc });
            entity.ToTable(table => table.HasCheckConstraint("CK_Booking_Range", "\"StartUtc\" < \"EndUtc\""));
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Business).WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Restrict); entity.HasOne(x => x.BusinessLocation).WithMany().HasForeignKey(x => x.BusinessLocationId).OnDelete(DeleteBehavior.Restrict); entity.HasOne(x => x.StaffMember).WithMany().HasForeignKey(x => x.StaffMemberId).OnDelete(DeleteBehavior.Restrict); entity.HasOne(x => x.ServiceOffering).WithMany().HasForeignKey(x => x.ServiceOfferingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BookingStatusHistory>(entity =>
        {
            entity.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.Reason).HasMaxLength(500); entity.HasIndex(x => new { x.BookingId, x.ChangedAtUtc }); entity.HasOne(x => x.Booking).WithMany(x => x.StatusHistory).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<BookingRescheduleHistory>(entity =>
        {
            entity.HasIndex(x => new { x.BookingId, x.ChangedAtUtc });
            entity.HasOne(x => x.Booking).WithMany(x => x.RescheduleHistory).HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<BookingWaitlistEntry>(entity =>
        {
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.HasIndex(x => new { x.ServiceOfferingId, x.Status, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.CustomerUserId, x.ServiceOfferingId }).IsUnique().HasFilter("\"Status\" = 'Active'");
            entity.ToTable(table => table.HasCheckConstraint("CK_BookingWaitlist_DateRange", "\"FromDate\" <= \"ToDate\""));
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ServiceOffering).WithMany().HasForeignKey(x => x.ServiceOfferingId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Review>(entity =>
        {
            entity.Property(x => x.Comment).HasMaxLength(1000); entity.Property(x => x.ModerationStatus).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.ConcurrencyToken).IsConcurrencyToken();
            entity.HasIndex(x => x.BookingId).IsUnique(); entity.HasIndex(x => new { x.BusinessId, x.ModerationStatus, x.CreatedAtUtc });
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Review_Rating", "\"Rating\" BETWEEN 1 AND 5");
                table.HasCheckConstraint("CK_Review_DimensionRatings", "(\"ResultRating\" IS NULL OR \"ResultRating\" BETWEEN 1 AND 5) AND (\"ProfessionalismRating\" IS NULL OR \"ProfessionalismRating\" BETWEEN 1 AND 5) AND (\"PunctualityRating\" IS NULL OR \"PunctualityRating\" BETWEEN 1 AND 5) AND (\"CleanlinessRating\" IS NULL OR \"CleanlinessRating\" BETWEEN 1 AND 5) AND (\"ValueRating\" IS NULL OR \"ValueRating\" BETWEEN 1 AND 5) AND (\"CommunicationRating\" IS NULL OR \"CommunicationRating\" BETWEEN 1 AND 5) AND (\"PhotoAccuracyRating\" IS NULL OR \"PhotoAccuracyRating\" BETWEEN 1 AND 5)");
            });
            entity.HasOne(x => x.Booking).WithOne().HasForeignKey<Review>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Business).WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Notification>(entity =>
        {
            entity.Property(x => x.EventType).HasMaxLength(100).IsRequired(); entity.Property(x => x.SubjectType).HasMaxLength(50).IsRequired(); entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Title).HasMaxLength(150).IsRequired(); entity.Property(x => x.Message).HasMaxLength(500).IsRequired(); entity.Property(x => x.ActionUrl).HasMaxLength(300).IsRequired();
            entity.HasIndex(x => new { x.Status, x.CreatedAtUtc }); entity.HasIndex(x => new { x.RecipientUserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.RecipientUserId, x.EventType, x.SubjectId }).IsUnique().HasFilter("\"EventType\" IN ('BookingReminder', 'SpaceMatch')");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NotificationPreference>(entity =>
        {
            entity.HasKey(x => x.UserId);
            entity.ToTable(table => table.HasCheckConstraint("CK_NotificationPreference_ReminderHours", "\"ReminderHoursBefore\" IN (2, 24, 48)"));
            entity.HasOne<ApplicationUser>().WithOne().HasForeignKey<NotificationPreference>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<PushDevice>(entity =>
        {
            entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired(); entity.Property(x => x.ProtectedToken).HasMaxLength(6000).IsRequired(); entity.Property(x => x.Platform).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique(); entity.HasIndex(x => new { x.UserId, x.RevokedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<AuditLog>(entity =>
        {
            entity.Property(x => x.Action).HasMaxLength(100).IsRequired(); entity.Property(x => x.SubjectType).HasMaxLength(50).IsRequired(); entity.Property(x => x.Details).HasMaxLength(1000);
            entity.HasIndex(x => new { x.SubjectType, x.SubjectId, x.OccurredAtUtc }); entity.HasIndex(x => x.OccurredAtUtc);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<SafetyCase>(entity =>
        {
            entity.Property(x => x.SubjectType).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Category).HasConversion<string>().HasMaxLength(40);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Resolution).HasConversion<string>().HasMaxLength(40);
            entity.Property(x => x.Details).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.DecisionReason).HasMaxLength(1000);
            entity.HasIndex(x => new { x.Status, x.Priority, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.SubjectType, x.SubjectId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.ReporterUserId, x.CreatedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ReporterUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserBlock>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.SubjectType, x.SubjectId });
            entity.Property(x => x.SubjectType).HasMaxLength(50);
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ExperienceEvent>(entity =>
        {
            entity.Property(x => x.EventType).HasMaxLength(50).IsRequired();
            entity.HasIndex(x => new { x.EventType, x.OccurredAtUtc });
            entity.HasIndex(x => x.OccurredAtUtc);
        });
        builder.Entity<ProductFeedback>(entity =>
        {
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Category).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Details).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.SearchTerm).HasMaxLength(150); entity.Property(x => x.City).HasMaxLength(100);
            entity.Property(x => x.MinimumPrice).HasPrecision(10, 2); entity.Property(x => x.MaximumPrice).HasPrecision(10, 2);
            entity.Property(x => x.AdminNote).HasMaxLength(1000);
            entity.Property(x => x.PublicTitle).HasMaxLength(120);
            entity.Property(x => x.PublicSummary).HasMaxLength(500);
            entity.HasIndex(x => new { x.Status, x.Kind, x.CreatedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ReporterUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.SetNull);
            entity.ToTable(table => table.HasCheckConstraint("CK_ProductFeedback_PriceRange", "\"MinimumPrice\" IS NULL OR \"MaximumPrice\" IS NULL OR \"MinimumPrice\" <= \"MaximumPrice\""));
        });
        builder.Entity<ProductFeedbackVote>(entity =>
        {
            entity.HasKey(x => new { x.ProductFeedbackId, x.UserId });
            entity.HasIndex(x => x.UserId);
            entity.HasOne(x => x.ProductFeedback).WithMany().HasForeignKey(x => x.ProductFeedbackId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<InsightBacklogItem>(entity =>
        {
            entity.Property(x => x.Title).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Evidence).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.AffectedSegment).HasMaxLength(200).IsRequired();
            entity.Property(x => x.BusinessValue).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Effort).HasMaxLength(20).IsRequired();
            entity.Property(x => x.PrivacySafetyAssessment).HasMaxLength(1500).IsRequired();
            entity.HasIndex(x => x.CreatedAtUtc);
            entity.HasOne(x => x.SourceFeedback).WithMany().HasForeignKey(x => x.SourceFeedbackId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedByAdminUserId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_InsightBacklogItem_Frequency", "\"Frequency\" > 0"));
        });
        builder.Entity<PostBookingSurvey>(entity =>
        {
            entity.Property(x => x.DiscoverySource).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.PriceExperience).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.ProviderChoiceReason).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.BookingHesitation).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.NextDesiredService).HasMaxLength(150);
            entity.HasIndex(x => x.BookingId).IsUnique();
            entity.HasIndex(x => new { x.CustomerUserId, x.CreatedAtUtc });
            entity.HasOne<Booking>().WithOne().HasForeignKey<PostBookingSurvey>(x => x.BookingId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CustomerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_PostBookingSurvey_Variant", "\"Variant\" BETWEEN 1 AND 2"));
        });
        builder.Entity<FeaturedPlacement>(entity =>
        {
            entity.Property(x => x.TargetType).HasConversion<string>().HasMaxLength(40);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Label).HasMaxLength(50).IsRequired();
            entity.Property(x => x.PreviewMonthlyPrice).HasPrecision(10, 2);
            entity.HasIndex(x => new { x.TargetType, x.Status, x.StartsAtUtc, x.EndsAtUtc });
            entity.HasIndex(x => new { x.TargetType, x.TargetId });
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_FeaturedPlacement_Range", "\"StartsAtUtc\" < \"EndsAtUtc\"");
                table.HasCheckConstraint("CK_FeaturedPlacement_Priority", "\"Priority\" BETWEEN 1 AND 10");
                table.HasCheckConstraint("CK_FeaturedPlacement_PreviewPrice", "\"PreviewMonthlyPrice\" BETWEEN 0 AND 9999");
            });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedByAdminUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PlanInterest>(entity =>
        {
            entity.HasKey(x => x.BusinessId);
            entity.Property(x => x.Plan).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<Business>().WithOne().HasForeignKey<PlanInterest>(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ConceptInterest>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.Concept });
            entity.Property(x => x.Concept).HasConversion<string>().HasMaxLength(20);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<SavedBusiness>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.BusinessId });
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<RecentlyViewedBusiness>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.BusinessId });
            entity.HasIndex(x => new { x.UserId, x.ViewedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<CuratedDiscoveryCollection>(entity =>
        {
            entity.Property(x => x.Title).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(90).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => new { x.IsActive, x.StartsAtUtc, x.EndsAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedByAdminUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CuratedDiscoveryCollectionBusiness>(entity =>
        {
            entity.HasKey(x => new { x.CollectionId, x.BusinessId });
            entity.HasIndex(x => new { x.CollectionId, x.DisplayOrder }).IsUnique();
            entity.HasOne(x => x.Collection).WithMany(x => x.Businesses).HasForeignKey(x => x.CollectionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<WorkspaceOpportunity>(entity =>
        {
            entity.Property(x => x.WorkspaceType).HasConversion<string>().HasMaxLength(40);
            entity.Property(x => x.OpportunityType).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.RatePeriod).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Title).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.RequiredSkills).HasMaxLength(1000);
            entity.Property(x => x.IncludedAmenities).HasMaxLength(1000);
            entity.Property(x => x.HouseRules).HasMaxLength(1500);
            entity.Property(x => x.ImageUrl).HasMaxLength(2048);
            entity.Property(x => x.ImageUrls).HasColumnType("text[]");
            entity.Property(x => x.RateAmount).HasPrecision(10, 2);
            entity.HasIndex(x => new { x.Status, x.StartDate });
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_WorkspaceOpportunity_Spaces", "\"SpacesAvailable\" BETWEEN 1 AND 50");
                table.HasCheckConstraint("CK_WorkspaceOpportunity_Dates", "\"EndDate\" IS NULL OR \"EndDate\" >= \"StartDate\"");
                table.HasCheckConstraint("CK_WorkspaceOpportunity_Rate", "\"RateAmount\" IS NULL OR \"RateAmount\" >= 0");
            });
            entity.HasOne(x => x.Business).WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<WorkspaceApplication>(entity =>
        {
            entity.Property(x => x.Message).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.ProfileSummary).HasMaxLength(1000);
            entity.Property(x => x.Skills).HasMaxLength(1000);
            entity.Property(x => x.Availability).HasMaxLength(500);
            entity.Property(x => x.PortfolioUrl).HasMaxLength(2048);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.HasIndex(x => new { x.OpportunityId, x.ApplicantUserId }).IsUnique();
            entity.HasOne(x => x.Opportunity).WithMany(x => x.Applications).HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ApplicantUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkspaceApplicantProfile>(entity =>
        {
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.Summary).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Skills).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Availability).HasMaxLength(500).IsRequired();
            entity.Property(x => x.PortfolioUrl).HasMaxLength(2048);
            entity.Property(x => x.PreferredCities).HasColumnType("text[]");
            entity.Property(x => x.PreferredOpportunityTypes).HasConversion(
                value => string.Join(',', value.Select(x => x.ToString())),
                value => value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<OpportunityType>).ToArray())
                .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<OpportunityType[]>(
                    (left, right) => left != null && right != null && left.SequenceEqual(right),
                    value => value.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    value => value.ToArray()));
            entity.Property(x => x.PreferredOpportunityTypes).HasMaxLength(100);
            entity.HasOne<ApplicationUser>().WithOne().HasForeignKey<WorkspaceApplicantProfile>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<WorkspaceApplicationStatusHistory>(entity =>
        {
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.HasIndex(x => new { x.ApplicationId, x.ChangedAtUtc });
            entity.HasOne(x => x.Application).WithMany(x => x.StatusHistory).HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<SavedWorkspaceOpportunity>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.OpportunityId });
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Opportunity).WithMany(x => x.Saves).HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<WorkspaceOpportunityReport>(entity =>
        {
            entity.Property(x => x.Reason).HasConversion<string>().HasMaxLength(30); entity.Property(x => x.Details).HasMaxLength(1000);
            entity.HasIndex(x => new { x.OpportunityId, x.ReporterUserId }).IsUnique();
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ReporterUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Opportunity).WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
