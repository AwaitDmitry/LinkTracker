using LinkTracker.Bot.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LinkTracker.Bot.Data.Configurations;

public class InboxMessageEntityConfiguration : IEntityTypeConfiguration<InboxMessageEntity>
{
    public void Configure(EntityTypeBuilder<InboxMessageEntity> builder)
    {
        builder.ToTable("inbox_messages");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id)
            .HasColumnName("id");

        builder.Property(m => m.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .IsRequired();

        builder.HasAlternateKey(m => m.IdempotencyKey)
            .HasName("uq_inbox_messages_idempotency_key");

        builder.Property(m => m.MessageKey)
            .HasColumnName("message_key")
            .HasColumnType("text");

        builder.Property(m => m.MessageType)
            .HasColumnName("message_type")
            .HasColumnType("text");

        builder.Property(m => m.Payload)
            .HasColumnName("payload")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(m => m.Headers)
            .HasColumnName("headers")
            .HasColumnType("text[]")
            .IsRequired();

        builder.Property(m => m.ErrorMessages)
            .HasColumnName("error_messages")
            .HasColumnType("text[]")
            .IsRequired();

        builder.Property(m => m.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(m => m.NextAttemptAt)
            .HasColumnName("next_attempt_at")
            .IsRequired();

        builder.Property(m => m.ProcessedAt)
            .HasColumnName("processed_at");

        builder.Property(m => m.DlqPublishedAt)
            .HasColumnName("dlq_published_at");

        builder.Property(m => m.RetryCount)
            .HasColumnName("retry_count")
            .IsRequired();

        builder.Property(m => m.Status)
            .HasColumnName("status")
            .HasColumnType("smallint")
            .HasConversion<short>()
            .IsRequired();

        builder.Property(m => m.SourceTopic)
            .HasColumnName("source_topic")
            .HasColumnType("text");

        builder.Property(m => m.SourcePartition)
            .HasColumnName("source_partition");

        builder.Property(m => m.SourceOffset)
            .HasColumnName("source_offset");

        builder.HasIndex(m => new { m.Status, m.NextAttemptAt, m.CreatedAt, m.Id })
            .HasDatabaseName("ix_inbox_messages_status_next_attempt_at_created_at_id");

        builder.HasIndex(m => new { m.CreatedAt, m.Id })
            .HasDatabaseName("ix_inbox_messages_created_at_id");
    }
}
