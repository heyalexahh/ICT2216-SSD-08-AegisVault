-- Audit DB migration V2
-- New event type for authorization denials - someone signed in hitting a route they're not allowed to.
--
-- This only ADDS an enum value; it doesn't touch any existing audit_log row, so every past entry's
-- hash, signature, previous-hash link and PoW anchor still check out. Keep audit migrations additive
-- for exactly this reason: never rewrite or re-type a column that feeds the row hash, or verification
-- breaks for everything already logged.
ALTER TYPE audit.event_type ADD VALUE IF NOT EXISTS 'ACCESS_DENIED';
