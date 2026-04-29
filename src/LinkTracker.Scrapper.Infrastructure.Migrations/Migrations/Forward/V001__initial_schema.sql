CREATE TABLE chats (
    chat_id BIGINT PRIMARY KEY
);

CREATE TABLE links (
    id            BIGSERIAL    PRIMARY KEY,
    url           TEXT         NOT NULL,
    last_checked_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT now(),
    last_updated_at TIMESTAMP WITH TIME ZONE NULL,
    CONSTRAINT uq_links_url UNIQUE (url)
);

CREATE TABLE chat_link (
    chat_id BIGINT NOT NULL REFERENCES chats(chat_id) ON DELETE CASCADE,
    link_id BIGINT NOT NULL REFERENCES links(id)      ON DELETE CASCADE,
    PRIMARY KEY (chat_id, link_id)
);

CREATE TABLE tags (
    id   BIGSERIAL PRIMARY KEY,
    name TEXT      NOT NULL,
    CONSTRAINT uq_tags_name UNIQUE (name)
);

CREATE TABLE link_tag (
    link_id BIGINT NOT NULL REFERENCES links(id) ON DELETE CASCADE,
    tag_id  BIGINT NOT NULL REFERENCES tags(id)  ON DELETE CASCADE,
    chat_id BIGINT NOT NULL REFERENCES chats(chat_id) ON DELETE CASCADE,
    PRIMARY KEY (link_id, chat_id, tag_id)
);

CREATE TABLE outbox_messages (
    id BIGSERIAL PRIMARY KEY,
    idempotency_key UUID NOT NULL,
    link_id BIGINT NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE NOT NULL DEFAULT now(),
    next_attempt_at TIMESTAMP WITH TIME ZONE NOT NULL,
    sent_at TIMESTAMP WITH TIME ZONE NULL,
    event_type SMALLINT NOT NULL,
    retry_count INTEGER NOT NULL DEFAULT 0,
    status SMALLINT NOT NULL DEFAULT 0,
    payload TEXT NOT NULL,
    error_messages TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],
    headers TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[],
    CONSTRAINT uq_outbox_messages_idempotency_key UNIQUE (idempotency_key)
);

CREATE INDEX ix_chat_link_link_id  ON chat_link (link_id);
CREATE INDEX ix_link_tag_chat_id   ON link_tag (chat_id);
CREATE INDEX ix_outbox_messages_status_created_at_id
    ON outbox_messages (status, created_at, id);
CREATE INDEX ix_outbox_messages_status_next_attempt_at_created_at_id
    ON outbox_messages (status, next_attempt_at, created_at, id);
CREATE INDEX ix_outbox_messages_created_at_id
    ON outbox_messages (created_at, id);
