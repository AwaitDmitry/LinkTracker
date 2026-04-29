using LinkTracker.Scrapper.Infrastructure.EF.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkTracker.Scrapper.Infrastructure.EF.Data.Configurations;

public class OutboxMessageEntityConfiguration : IEntityTypeConfiguration<OutboxMessageEntity>
{
    public void Configure(EntityTypeBuilder<OutboxMessageEntity> builder)
    {
        builder.ToTable("outbox_messages");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id)
            .HasColumnName("id");

        builder.Property(m => m.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .IsRequired();

        builder.HasAlternateKey(m => m.IdempotencyKey)
            .HasName("uq_outbox_messages_idempotency_key");

        builder.Property(m => m.LinkId)
            .HasColumnName("link_id")
            .IsRequired();

        builder.Property(m => m.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(m => m.NextAttemptAt)
            .HasColumnName("next_attempt_at")
            .IsRequired();

        builder.Property(m => m.SentAt)
            .HasColumnName("sent_at");

        builder.Property(m => m.EventType)
            .HasColumnName("event_type")
            .HasColumnType("smallint")
            .HasConversion<short>()
            .IsRequired();

        builder.Property(m => m.RetryCount)
            .HasColumnName("retry_count")
            .IsRequired();

        builder.Property(m => m.Status)
            .HasColumnName("status")
            .HasColumnType("smallint")
            .HasConversion<short>()
            .IsRequired();

        builder.Property(m => m.Payload)
            .HasColumnName("payload")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(m => m.ErrorMessages)
            .HasColumnName("error_messages")
            .HasColumnType("text[]")
            .IsRequired();

        builder.Property(m => m.Headers)
            .HasColumnName("headers")
            .HasColumnType("text[]")
            .IsRequired();

        builder.HasIndex(m => new { m.Status, m.CreatedAt, m.Id })
            .HasDatabaseName("ix_outbox_messages_status_created_at_id");

        builder.HasIndex(m => new { m.Status, m.NextAttemptAt, m.CreatedAt, m.Id })
            .HasDatabaseName("ix_outbox_messages_status_next_attempt_at_created_at_id");

        builder.HasIndex(m => new { m.CreatedAt, m.Id })
            .HasDatabaseName("ix_outbox_messages_created_at_id");
    }
}
