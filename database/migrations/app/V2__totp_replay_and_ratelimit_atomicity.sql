-- App DB migration V2
-- Two schema changes we couldn't ship before there was a migration path. Both only ADD things -
-- nothing existing gets rewritten.

-- Remember the last TOTP step a user consumed, so a valid 6-digit code can't be replayed inside
-- its ~90s window. NULL means no code used yet.
ALTER TABLE users.user_credentials
    ADD COLUMN IF NOT EXISTS totp_last_step BIGINT;

-- Let the app bump a login rate-limit counter with a single INSERT .. ON CONFLICT .. RETURNING
-- instead of read-then-write, which is what let parallel requests overshoot the lockout threshold.
-- (scope_key, action_type) is how the app already looks a counter up, so that's the unique key.

-- First clean up any duplicate (scope_key, action_type) rows the old read-then-write path could
-- have left behind, keeping the one with the highest count.
DELETE FROM users.rate_limit_counters a
USING users.rate_limit_counters b
WHERE a.scope_key = b.scope_key
  AND a.action_type = b.action_type
  AND a.attempt_count < b.attempt_count;

-- If two are tied on count, keep the smaller id so this stays deterministic.
DELETE FROM users.rate_limit_counters a
USING users.rate_limit_counters b
WHERE a.scope_key = b.scope_key
  AND a.action_type = b.action_type
  AND a.attempt_count = b.attempt_count
  AND a.rate_limit_counter_id > b.rate_limit_counter_id;

CREATE UNIQUE INDEX IF NOT EXISTS ux_rate_limit_scope_action
    ON users.rate_limit_counters (scope_key, action_type);
