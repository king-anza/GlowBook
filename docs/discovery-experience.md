# Discovery depth

UX-204 through UX-206 make discovery more useful without requiring location access or a third-party map service.

## Location and map/list

- Location is optional, requested only after a clear user action, retained in the current page session and never persisted by Glow.
- City, suburb and province remain full manual fallbacks. Declining or lacking device permission never blocks discovery.
- The current search area is stated in text. List and map-style views expose the same API-ranked results.
- The map-style view plots only public business coordinates and loads no map tiles, tracking SDK or paid provider. Every marker is a keyboard-accessible named link.

## Saved and recently viewed salons

- Saved salons and the latest 20 viewed salons are private, authenticated, cross-device records.
- Users can save/unsave from discovery and clear their entire recent history. Deleting an account cascades both datasets.
- Recently viewed records contain only user, business and timestamp; no search text or coordinates are retained.

## Collections

- Popular nearby uses active review count and rating, with distance only when location is shared.
- Available soon uses published weekly availability and the next computed date through the coming weekend.
- Highly rated requires at least three active reviews and then ranks by rating and review count.
- Seasonal collections contain approved salons, a public editorial selection explanation and a saved display order. Administrators can schedule, pause and audit them.
