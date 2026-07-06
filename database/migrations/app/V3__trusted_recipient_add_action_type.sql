-- App DB migration V3
-- New rate-limit action type so adding a trusted recipient gets its own throttle bucket, separate
-- from transaction submits. Additive enum value only.
ALTER TYPE users.action_type ADD VALUE IF NOT EXISTS 'TRUSTED_RECIPIENT_ADD';
