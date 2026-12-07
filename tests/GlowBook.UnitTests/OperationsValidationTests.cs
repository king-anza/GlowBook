using System.ComponentModel.DataAnnotations;
using GlowBook.Application.Operations;
using GlowBook.Domain.Operations;

namespace GlowBook.UnitTests;

public sealed class OperationsValidationTests
{
    [Fact]
    public void Safety_reports_require_a_supported_subject_and_useful_detail()
    {
        var request = new SafetyCaseRequest("Password", Guid.NewGuid(), SafetyCaseCategory.Other, "Too short");
        var errors = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.True(errors.Count >= 2);
    }

    [Fact]
    public void Experience_events_reject_unapproved_event_names()
    {
        var request = new ExperienceEventRequest("EmailAddressCaptured", 1);
        var errors = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
    }

    [Fact]
    public void Product_suggestions_require_useful_detail()
    {
        var request = new ProductSuggestionRequest(ProductFeedbackCategory.Feature, "Too short", false);

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), [], true));
    }

    [Fact]
    public void Search_gap_prices_reject_negative_values()
    {
        var request = new SearchGapRequest(ProductFeedbackCategory.PriceRange,
            "I could not find an option in my price range.", null, null, -1, 500);

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), [], true));
    }

    [Fact]
    public void Provider_feedback_requires_useful_detail()
    {
        var request = new ProviderFeedbackRequest(ProductFeedbackCategory.Calendar, "Too short");

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), [], true));
    }

    [Fact]
    public void Post_booking_survey_rejects_unknown_variant()
    {
        var request = new PostBookingSurveyRequest(3, SurveyDiscoverySource.Google, null,
            SurveyProviderChoiceReason.StyleOrPortfolio, null, "Gel manicure");

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), [], true));
    }

    [Fact]
    public void Insight_backlog_requires_evidence_and_privacy_review()
    {
        var request = new InsightBacklogRequest(null, "Idea", "Too short", 0, "All", "Low value", "Tiny", "Not reviewed");

        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), [], true));
    }
}
