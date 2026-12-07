using System.Text.Json.Serialization;

namespace GlowBook.Domain.Operations;

public enum NotificationStatus { Pending, Sent, Failed }

public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid RecipientUserId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string SubjectType { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string ActionUrl { get; set; } = string.Empty;
    public DateTime? ReadAtUtc { get; set; }
    public DateTime? PushProcessedAtUtc { get; set; }
    public DateTime? PushDeliveredAtUtc { get; set; }
}

public sealed class NotificationPreference
{
    public Guid UserId { get; set; }
    public bool BookingPush { get; set; } = true;
    public bool ApplicationPush { get; set; } = true;
    public bool AccountPush { get; set; } = true;
    public bool ReminderPush { get; set; } = true;
    public bool ReminderEmail { get; set; } = true;
    public int ReminderHoursBefore { get; set; } = 24;
    public bool EmailFallback { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class PushDevice
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string ProtectedToken { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string SubjectType { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter<SafetyCaseStatus>))]
public enum SafetyCaseStatus { Submitted, UnderReview, Actioned, Dismissed }
[JsonConverter(typeof(JsonStringEnumConverter<SafetyCasePriority>))]
public enum SafetyCasePriority { Standard, High, Critical }
[JsonConverter(typeof(JsonStringEnumConverter<SafetyCaseCategory>))]
public enum SafetyCaseCategory { FakeListing, UnsafeConduct, Harassment, Discrimination, MisleadingContent, ImageConsent, BookingDispute, Other }
[JsonConverter(typeof(JsonStringEnumConverter<SafetyResolution>))]
public enum SafetyResolution { None, NoBreachFound, WarningIssued, ContentRemoved, BusinessSuspended, ReferredForFollowUp }

public sealed class SafetyCase
{
    public Guid Id { get; set; }
    public Guid ReporterUserId { get; set; }
    public string SubjectType { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public SafetyCaseCategory Category { get; set; }
    public SafetyCaseStatus Status { get; set; } = SafetyCaseStatus.Submitted;
    public SafetyCasePriority Priority { get; set; } = SafetyCasePriority.Standard;
    public SafetyResolution Resolution { get; set; }
    public string Details { get; set; } = string.Empty;
    public string? DecisionReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}

public sealed class UserBlock
{
    public Guid UserId { get; set; }
    public string SubjectType { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class ExperienceEvent
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public int Value { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter<ProductFeedbackKind>))]
public enum ProductFeedbackKind { Suggestion, SearchGap, ProviderSuggestion, ProviderTrend }
[JsonConverter(typeof(JsonStringEnumConverter<ProductFeedbackCategory>))]
public enum ProductFeedbackCategory
{
    Feature, Service, Provider, BookingFriction, Style, Specialist, PriceRange, Location, HomeService, Availability,
    Calendar, Portfolio, Promotion, Staff, Reminder, Reporting, OfflineDemand, SeasonalChange, MissingService, PriceObjection, Other
}
[JsonConverter(typeof(JsonStringEnumConverter<ProductFeedbackStatus>))]
public enum ProductFeedbackStatus { Received, Reviewing, Researching, Planned, Building, Released, NotPlanned, Closed }
[JsonConverter(typeof(JsonStringEnumConverter<SurveyDiscoverySource>))]
public enum SurveyDiscoverySource { GlowSearch, Google, SocialMedia, FriendOrFamily, ReturningCustomer, Other }
[JsonConverter(typeof(JsonStringEnumConverter<SurveyPriceExperience>))]
public enum SurveyPriceExperience { AsExpected, LowerThanExpected, HigherThanExpected, NotSure }
[JsonConverter(typeof(JsonStringEnumConverter<SurveyProviderChoiceReason>))]
public enum SurveyProviderChoiceReason { StyleOrPortfolio, Availability, Price, ReviewsOrTrust, Location, ReturningProvider, Other }
[JsonConverter(typeof(JsonStringEnumConverter<SurveyBookingHesitation>))]
public enum SurveyBookingHesitation { None, Price, Availability, Trust, Policies, Other }

public sealed class ProductFeedback
{
    public Guid Id { get; set; }
    public Guid? ReporterUserId { get; set; }
    public Guid? BusinessId { get; set; }
    public ProductFeedbackKind Kind { get; set; }
    public ProductFeedbackCategory Category { get; set; }
    public ProductFeedbackStatus Status { get; set; } = ProductFeedbackStatus.Received;
    public bool IsAnonymous { get; set; }
    public string Details { get; set; } = string.Empty;
    public string? SearchTerm { get; set; }
    public string? City { get; set; }
    public decimal? MinimumPrice { get; set; }
    public decimal? MaximumPrice { get; set; }
    public string? AdminNote { get; set; }
    public bool IsPublic { get; set; }
    public string? PublicTitle { get; set; }
    public string? PublicSummary { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class ProductFeedbackVote
{
    public Guid ProductFeedbackId { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public ProductFeedback ProductFeedback { get; set; } = null!;
}

public sealed class InsightBacklogItem
{
    public Guid Id { get; set; }
    public Guid? SourceFeedbackId { get; set; }
    public Guid CreatedByAdminUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
    public int Frequency { get; set; }
    public string AffectedSegment { get; set; } = string.Empty;
    public string BusinessValue { get; set; } = string.Empty;
    public string Effort { get; set; } = string.Empty;
    public string PrivacySafetyAssessment { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public ProductFeedback? SourceFeedback { get; set; }
}

public sealed class PostBookingSurvey
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid CustomerUserId { get; set; }
    public int Variant { get; set; }
    public SurveyDiscoverySource? DiscoverySource { get; set; }
    public SurveyPriceExperience? PriceExperience { get; set; }
    public SurveyProviderChoiceReason? ProviderChoiceReason { get; set; }
    public SurveyBookingHesitation? BookingHesitation { get; set; }
    public string? NextDesiredService { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
