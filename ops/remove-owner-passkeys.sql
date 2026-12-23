-- For an owner who lost every device: removes the passkeys of the owner's account, so the password works again, and ends
-- all sessions. Only someone with access to the database server can run it. Add a new passkey right afterwards.
--
--   psql "$DATABASE_URL" --set ON_ERROR_STOP=1 --file ops/remove-owner-passkeys.sql
BEGIN;
DELETE FROM passkeys USING users WHERE users.id = passkeys.user_id AND users.is_owner AND NOT users.is_sample;
UPDATE users SET session_version = session_version + 1, failed_sign_ins = 0, locked_until = NULL WHERE is_owner AND NOT is_sample;
COMMIT;
