# Studio review: owner, reviewer and email

Studio owners submit from **Professional → Setup checklist**. One successful submission puts the studio in the admin review queue and creates one in-app owner receipt. Repeated requests while it is waiting do not clear the submission time, duplicate the receipt or re-open an approved or suspended studio. Saving an approved studio's completed profile puts it back in review under the existing edit policy. If a submission is rejected, the owner can see the reason after signing in, correct the studio, and resubmit.

The reviewer must be a GlowBook user with the **Admin** role. Admins can open **Admin centre → Professional approvals** whether or not email is configured. The first approval/rejection of a pending studio wins; a conflicting decision returns HTTP 409 and the reviewer should refresh. The approved and suspended states have separate suspend/reactivate actions.

By default no email is sent for this workflow. To opt in only after an operator verifies the sender and reviewer:
- Configure the existing Resend or SMTP provider and its approved public HTTPS base URL.
- Set `StudioReview__ReviewerUserId` to the ID of the named, active, email-confirmed **Admin** (not an address or mailbox). Leave it unset for owner-only notices. This optional account receives an in-app submission alert even if email is off; other admins still see the queue.
- Set `StudioReview__EmailEnabled=true` only for the approved environment. The worker looks up the recipient from the current account; administrators must also retain the configured ID and role, and owners must still own the studio and permit email fallback when in-app push has not already reached them. No public studio contact address or review reason goes into an email. The built-in worker serializes concurrent attempts; ambiguous provider acceptance after a transport failure can still cause a retry.
- Test with approved fixture accounts and approved test-only recipients. A status already handled in-app while email was off is not emailed retroactively.

No account has been selected and no live email is authorized by this file. Studio-review mail is separate from customer booking receipts and studio booking alerts.
