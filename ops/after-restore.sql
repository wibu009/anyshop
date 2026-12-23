-- Runs after a restore. A backup remembers sessions that have ended and security changes that the owner has stopped since,
-- and none of them may come back to life.
BEGIN;
UPDATE users SET session_version = session_version + 1000;
UPDATE pending_changes SET status = 'Cancelled', closed_at = now(), content = '{}' WHERE status = 'Waiting';
UPDATE notifications SET next_attempt_at = NULL WHERE sent_at IS NULL;
COMMIT;
