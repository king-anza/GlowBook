# Trust, safety and experience analytics

## Safety cases and enforcement

Authenticated users can report a business, booking, portfolio image, Glow Spaces opportunity or review. Reports use a controlled category, require useful detail and expose `Submitted`, `UnderReview`, `Actioned` or `Dismissed` status to the reporter. Duplicate open reports from the same reporter for the same subject and category are rejected.

The administrator queue places unsafe conduct, harassment and discrimination first, followed by fake-listing, image-consent and booking-dispute cases. An administrator must record a reason before changing a case. Decisions and enforcement create audit events linked to both the case and its subject. Supported direct enforcement is business suspension and portfolio-image removal; other cases can be referred for follow-up without claiming an automated outcome.

Blocking is private to the account. Blocked businesses are removed from that user's mobile discovery results and can be unblocked in the Safety centre.

New portfolio images require the professional to confirm that every identifiable person consented to publication. Legacy images without a recorded confirmation are excluded from public profiles until the owner confirms consent. Consent confirmation and moderation actions are audited.

## Privacy-conscious experience analytics

The client records only controlled event names and an optional numeric count:

- search performed, succeeded, returned no results or was abandoned;
- booking started or completed;
- professional onboarding submitted.

The event store does **not** retain search text, location coordinates, IP addresses, email addresses, user identifiers, persistent device identifiers or free-form metadata. Administrators receive aggregate counts and rates only. Repeat-customer and onboarding totals are derived from existing booking and business records rather than copied into analytics events.

Experience events are retained for 90 days. Expired rows are deleted when new events are accepted. This operational limit must be reviewed with the wider POPIA retention policy before production launch. Safety cases and audit records are not governed by the analytics retention window; their final retention period remains an owner/legal-policy decision.
