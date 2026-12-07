# Migration review

- `InitialIdentity`: Identity users/roles, hashed refresh-token records and seeded Customer/Professional/Admin roles.
- `AddProfessionalProfiles`: businesses, one primary location constraint and staff ownership.
- `AddServiceCatalogue`: seeded categories, services/offerings, decimal prices, duration/buffer checks and uniqueness constraints.
- `AddAvailability`: recurring hours, date exceptions and blocked periods with range checks.
- `AddBookings`: booking snapshots, idempotency uniqueness, status history, concurrency token and staff/time indexes.
- `AddReviews`: one review per booking, 1–5 database check, customer/business ownership and moderation index.
- `AddOperationsAndPrivacy`: notification queue, security audit log and marketing-consent fields.
- `AddPortfolioImages`: maximum-position metadata, HTTPS links enforced by API validation, unique display order per business and cascade cleanup.
- `AddPrivacyNoticeAcceptance`: separately versioned and timestamped privacy-notice acceptance on user accounts.
- `AddBusinessLocationCoordinates`: optional latitude/longitude fields for primary salon locations, with database range constraints. Existing address-only salons remain valid and continue to appear in manual city/suburb searches; they are excluded only when a customer explicitly enables distance-based discovery.
- `AddDemoBusinessFlag`: classifies seeded or administrator-selected salons as demo data independently of their active/suspended marketplace status.
- `AddProfessionalWorkspaceCapacity`: adds an optional, owner-managed chair or workspace label to staff. Existing staff remain valid with no assignment; the calendar treats an unassigned staff member as an independent capacity lane until the owner assigns a shared workspace label.
- `AddBookingTimelineRemindersAndPricing`: adds configurable email reminder timing, service add-ons and deposit/estimated-extra terms, plus immutable booking price snapshots. Existing preferences default to email reminders 24 hours before appointments, and existing bookings backfill their estimated total from the original base-price snapshot.
- `AddCustomerVoice`: extends verified completed-booking reviews with optional 1–5 result, professionalism, punctuality, cleanliness, value, communication and photo-accuracy ratings plus a book-again response. It also adds categorized customer suggestions and anonymous search-gap feedback with moderation status, optional search context, price-range constraints and nullable reporter ownership for account deletion.
- `AddProviderVoiceAndBookingSurveys`: links internal feedback to an optional owned studio for professional tool requests and demand trends. It adds one structured post-booking survey per completed booking, two validated rotating variants, typed answer fields, customer ownership and database constraints/indexes for eligibility, export and aggregate analysis.
- `AddProductProposalInsights`: adds moderator-authored public proposal copy, unique per-user proposal supports and evidence-gated insight backlog records. It does not publish original feedback text or create external development issues.

These migrations are generated and model-drift checks pass, but they have not been applied to a user or production database. Before applying, generate and inspect an idempotent SQL script, verify a backup, use least-privilege deployment credentials and follow `operations-runbook.md`.
