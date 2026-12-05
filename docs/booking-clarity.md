# Booking clarity, reminders and calendar export

Glow keeps appointment progress and expected cost understandable without collecting payment.

## Progress timeline

- Customer booking details combine immutable status history, reschedule history and reminder events into a chronological timeline.
- The current status is labelled separately from earlier events. Requested, confirmed, rejected, completed, no-show and cancelled transitions retain server timestamps.
- Reschedules show when a new time was requested, while the booking’s normal actions continue to enforce ownership, status and concurrency rules.

## Reminders and calendar files

- Customers can choose push and email appointment reminders and select 2, 24 or 48 hours before the appointment.
- Reminder generation uses the customer’s saved interval, creates one reminder event per booking and keeps in-app delivery available when email or push is disabled.
- An authenticated customer can download an RFC 5545-compatible `.ics` event for an active booking. The file contains UTC start/end values, the salon IANA time-zone identifier and a stable booking UID for Google, Apple and other calendar clients.

## Price clarity

- A professional can configure a base price, optional priced add-ons, a displayed deposit amount and a note for estimated extras.
- Before submission, the customer sees the base price, selected add-ons, estimated total, deposit wording and the salon cancellation policy.
- Selected add-ons and all displayed price terms are snapshotted onto the booking so later catalogue changes do not rewrite the customer’s booking record.
- Deposit information is descriptive only. Glow does not collect, authorise or record a payment.
