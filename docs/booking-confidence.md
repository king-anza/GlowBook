# Booking confidence and retention

Glow’s extended booking flow keeps appointment availability authoritative on the server and stores all appointment timestamps in UTC.

## Calendar and time zones

- Customers can move through six calendar months and request the earliest opening within the next 90 days.
- Alternative professionals are limited to active offerings for the same service and show only server-calculated availability.
- The booking screen names both the salon’s IANA time zone and the customer device time zone. Dates and times are grouped and rendered in the salon time zone so travellers can compare them deliberately.

## Rescheduling and rebooking

- Pending or confirmed appointments may be rescheduled until 24 hours before their start. This platform cutoff is shown before the action alongside the salon’s cancellation policy.
- Rescheduling uses the booking concurrency token, revalidates the chosen slot under the staff lock, returns confirmed bookings to pending, and requires the professional to confirm the new time.
- Previous and new timestamps are retained in dedicated reschedule history and the security audit log.
- A completed booking exposes a shortcut to the same service and professional. The customer still chooses a currently available slot, and a new idempotent booking is created with current service pricing.

## Waitlists

- A signed-in customer may join one active waitlist per offering for a date range of up to 31 days within the next 90 days.
- Entries expire at the end of the requested salon-local date and can be cancelled by their owner.
- When cancellation or rescheduling releases a matching time, the server serialises matching and notifies the earliest active entry first. The notification explicitly says that the appointment is not held; the normal concurrency-safe booking flow decides who secures it.
- Waitlist responses and notifications do not expose other customers or their position.

No payment or deposit collection is introduced by these flows.
