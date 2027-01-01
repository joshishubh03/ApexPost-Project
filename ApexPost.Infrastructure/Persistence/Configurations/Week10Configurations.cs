using ApexPost.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApexPost.Infrastructure.Persistence.Configurations;

public sealed class CounterIntakeRowConfiguration : IEntityTypeConfiguration<CounterIntakeRow>
{
    public void Configure(EntityTypeBuilder<CounterIntakeRow> entity)
    {
        entity.ToTable("Intakes", table =>
        {
            table.HasCheckConstraint("CK_Intakes_Condition", "[Condition] IN ('Good','Damaged','Wet','Opened')");
            table.HasCheckConstraint("CK_Intakes_TrackingNumber", CourierShipmentRowConfiguration.TrackingNumberCheck);
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TrackingNumber).HasMaxLength(12).IsUnicode(false).IsRequired();
        entity.Property(x => x.Condition).HasMaxLength(16).IsUnicode(false).IsRequired();
        entity.Property(x => x.Notes).HasMaxLength(500);
        entity.Property(x => x.CapturedAtUtc).HasColumnType("datetime2(3)");
        entity.Property(x => x.ReceivedAtUtc).HasColumnType("datetime2(3)");
        entity.Property(x => x.DeviceId).HasMaxLength(64).IsUnicode(false);
        entity.Property(x => x.IdempotencyKey).HasMaxLength(64).IsUnicode(false);
        // Intakes of one shipment, newest first.
        entity.HasIndex(x => new { x.TrackingNumber, x.CapturedAtUtc });
        // One intake per outbox entry, even if the idempotency middleware were bypassed.
        entity.HasIndex(x => x.IdempotencyKey).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
    }
}

public sealed class IdempotencyKeyRowConfiguration : IEntityTypeConfiguration<IdempotencyKeyRow>
{
    public void Configure(EntityTypeBuilder<IdempotencyKeyRow> entity)
    {
        entity.ToTable("IdempotencyKeys");
        entity.HasKey(x => x.Key);
        entity.Property(x => x.Key).HasMaxLength(64).IsUnicode(false);
        entity.Property(x => x.Method).HasMaxLength(8).IsUnicode(false).IsRequired();
        entity.Property(x => x.Path).HasMaxLength(256).IsRequired();
        entity.Property(x => x.UserName).HasMaxLength(100);
        entity.Property(x => x.DeviceId).HasMaxLength(64).IsUnicode(false);
        entity.Property(x => x.ContentType).HasMaxLength(100).IsUnicode(false);
        entity.Property(x => x.Location).HasMaxLength(256);
        entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        entity.Property(x => x.CompletedAtUtc).HasColumnType("datetime2(3)");
        // Clean-up of old keys by age.
        entity.HasIndex(x => x.CreatedAtUtc);
    }
}
