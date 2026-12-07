# Core API

- Authentication: register customer/professional, login, rotate refresh token, logout, verify/resend email, forgot/reset password.
- Account: current user, data export, profile correction and anonymisation.
- Professional: business profile/submission, staff and workspace assignment, services, offerings, activation, portfolio links, weekly availability, exceptions, conflict-safe blocked time, owner calendar/capacity, aggregated insights and booking management.
- Public: categories, business discovery/detail/reviews and server-calculated staff slots.
- Customer: create/list/cancel bookings and create/update/delete reviews.
- Administrator: pending business review, approve/reject/suspend, review and portfolio moderation, support user/booking lists and audit logs.

Administrator access is never publicly assignable. The first administrator is created through the temporary operator-controlled bootstrap documented in `operations-runbook.md`.
The role-aware mobile Admin Centre exposes pending-business approval, support-user, booking-oversight, review and portfolio moderation queues, and audit-log workflows.

All application routes are under `/api/v1`; health remains at `/health`. Authenticated writes derive actor/owner IDs from the JWT. Validation uses data annotations and consistent Problem Details. List sizes are bounded. Booking conflicts and stale state return conflict responses.

Booking creation accepts an RFC 3339 `startUtc` instant and a customer-scoped idempotency key. The server normalises the key, revalidates a server-calculated slot, snapshots the price and service duration, and reserves the service duration plus cleanup buffer in `endUtc`. Booking and account-export responses expose the immutable price and duration snapshots. Weekly availability, added availability, partial/full-day unavailable exceptions, blocked periods, and existing pending/confirmed bookings all contribute to slot calculation. Only approved businesses, active locations/services/offerings, and active staff accepting bookings can expose slots. Discovery and review lists use bounded, navigable pagination.

The professional calendar accepts an owner-scoped range of at most seven days and an optional owned staff identifier. It returns bookings, removable blocked periods, staff/workspace assignments, daily scheduled/booked/blocked minutes, utilisation and conflict explanations in the location time zone. New blocked periods that overlap a pending or confirmed booking return HTTP 409. Professional insights accept 30- or 90-day periods and return aggregate volume, completion, cancellation, no-show and capacity data. Repeat-customer totals are suppressed until the period contains at least three distinct customers; no customer names or notes are returned.

Customer Voice endpoints accept customer suggestions and anonymous search gaps under `/api/v1/feedback`. `GET /api/v1/feedback/proposals` returns only moderator-written public proposal copy; authenticated users add or remove one support through `PUT|DELETE /api/v1/feedback/proposals/{id}/vote`. Professional-only `/api/v1/professional/feedback/suggestions` and `/trends` endpoints require an owned studio and accept only their respective structured categories. Customers retrieve eligible completed-booking survey invitations from `GET /api/v1/bookings/surveys` and submit the assigned three-question variant once through `POST /api/v1/bookings/{id}/survey`; ownership, completion, variant and uniqueness are enforced server-side. Administrators use `/api/v1/admin/customer-insights` and `/api/v1/admin/insight-backlog` for aggregate analysis and evidence-gated planning candidates.

The endpoint definitions in `src/GlowBook.Api/Program.cs` are authoritative. A generated OpenAPI document can be added at release time if a compatible .NET 10 package is selected; no documentation runtime dependency is needed for MVP behaviour.
