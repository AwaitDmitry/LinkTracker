CREATE SCHEMA IF NOT EXISTS ${schema};

CREATE TABLE IF NOT EXISTS ${schema}.inbox_messages (
    id BIGSERIAL PRIMARY KEY,
    idempotency_key UUID NOT NULL,
    message_key TEXT NULL,
    message_type TEXT NULL,
    payload TEXT NOT NULL,
    headers TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],
    error_messages TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT now(),
    next_attempt_at TIMESTAMP WITH TIME ZONE NOT NULL,
    processed_at TIMESTAMP WITH TIME ZONE NULL,
    dlq_published_at TIMESTAMP WITH TIME ZONE NULL,
    retry_count INTEGER NOT NULL DEFAULT 0,
    status SMALLINT NOT NULL DEFAULT 0,
    source_topic TEXT NULL,
    source_partition INTEGER NULL,
    source_offset BIGINT NULL,
    CONSTRAINT uq_inbox_messages_idempotency_key UNIQUE (idempotency_key)
);

CREATE INDEX IF NOT EXISTS ix_inbox_messages_status_next_attempt_at_created_at_id
    ON ${schema}.inbox_messages (status, next_attempt_at, created_at, id);

CREATE INDEX IF NOT EXISTS ix_inbox_messages_created_at_id
    ON ${schema}.inbox_messages (created_at, id);
