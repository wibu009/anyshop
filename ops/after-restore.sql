-- Runs after a restore. A backup remembers sessions that have ended and security changes that the owner has stopped since,
-- and none of them may come back to life. Nothing that was done since may be done twice.
BEGIN;
UPDATE users SET session_version = session_version + 1000;
UPDATE pending_changes SET status = 'Cancelled', closed_at = now(), content = '{}' WHERE status = 'Waiting';
UPDATE notifications SET next_attempt_at = NULL WHERE sent_at IS NULL;
-- A refund that the backup has not sent yet may have been sent since. Only a first try goes out without asking the gateway.
UPDATE outbox_messages SET attempts = attempts + 1 WHERE done_at IS NULL AND attempts = 0;

-- The customers got these messages after the backup, or the news are old by now.
-- A backup of an older version does not have them.
DO $$
BEGIN
  IF to_regclass('customer_messages') IS NOT NULL THEN
    UPDATE customer_messages SET status = 'Skipped', problem = 'The shop was restored from a backup.', sealed_token = NULL, closed_at = now()
    WHERE status IN ('Waiting', 'Sending');
  END IF;
  -- The provider may have issued these since, so the shop asks before it tries.
  IF to_regclass('invoices') IS NOT NULL THEN
    UPDATE invoices SET tried_at = now() WHERE status = 'Waiting';
  END IF;
  -- A customer may have signed out since.
  IF to_regclass('shop_account_sessions') IS NOT NULL THEN
    DELETE FROM shop_account_sessions;
  END IF;
  -- The numbers of transactions belong to the old database server. The copy of the audit log looks again.
  IF to_regclass('audit_copy') IS NOT NULL THEN
    UPDATE audit_copy SET next_entry_id = NULL, next_after = NULL;
  END IF;
END $$;
COMMIT;
