# PAN eradication runbook

Migration `EliminateFeePanStorage` is forward-only. It reports only the count of PAN-shaped Fee rows, derives Last4, and drops both full-number columns in the same migration. It never prints or copies the complete value. Stop deployment on any migration failure and use a reviewed forward-fix; do not recreate the removed columns.

Before production execution:

1. Create an encrypted, access-controlled backup and record its retention/expiry owner.
2. Run the migration on a sanitized clone and confirm the notice contains counts only.
3. Confirm `Fees` has only `SourceCardLastFour` and `DestinationCardLastFour`.
4. Run the negative SQL and artifact scans.
5. Expire or cryptographically destroy historical backups/exports containing PAN according to the approved retention policy. This is an operational action and is not performed by the application migration.

Recovery uses the pre-migration encrypted backup only under incident authorization. Restoring it reintroduces sensitive data and must occur in an isolated environment followed immediately by the forward migration.
