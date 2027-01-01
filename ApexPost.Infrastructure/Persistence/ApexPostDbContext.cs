using ApexPost.Infrastructure.Persistence.Configurations;
using ApexPost.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ApexPost.Infrastructure.Persistence;

/// <summary>
/// Relational write model for ApexPostDb. Mapping lives in one IEntityTypeConfiguration class per entity
/// (Configurations/*). Domain records are mapped to and from these rows at the repository boundary.
/// Registered as a scoped service: one DbContext per request, shared by repositories and the unit of work.
/// </summary>
public sealed class ApexPostDbContext(DbContextOptions<ApexPostDbContext> options) : DbContext(options)
{
    public DbSet<BranchRow> Branches => Set<BranchRow>();
    public DbSet<CounterTerminalRow> CounterTerminals => Set<CounterTerminalRow>();
    public DbSet<StaffRow> Staff => Set<StaffRow>();
    public DbSet<StaffRoleRow> StaffRoles => Set<StaffRoleRow>();
    public DbSet<ProductRow> Products => Set<ProductRow>();
    public DbSet<ProductCategoryRow> ProductCategories => Set<ProductCategoryRow>();
    public DbSet<TaxCategoryRow> TaxCategories => Set<TaxCategoryRow>();
    public DbSet<BranchStockRow> BranchStock => Set<BranchStockRow>();
    public DbSet<StockAdjustmentRow> StockAdjustments => Set<StockAdjustmentRow>();
    public DbSet<ShippingZoneRow> ShippingZones => Set<ShippingZoneRow>();
    public DbSet<ShippingRateRow> ShippingRates => Set<ShippingRateRow>();
    public DbSet<ShipmentRow> Shipments => Set<ShipmentRow>();
    public DbSet<IdentityVerificationRow> IdentityVerifications => Set<IdentityVerificationRow>();
    public DbSet<MoneyOrderRow> MoneyOrders => Set<MoneyOrderRow>();
    public DbSet<CounterTransactionRow> CounterTransactions => Set<CounterTransactionRow>();
    public DbSet<TransactionLineRow> TransactionLines => Set<TransactionLineRow>();
    public DbSet<PaymentRow> Payments => Set<PaymentRow>();
    public DbSet<AuditEntryRow> AuditEntries => Set<AuditEntryRow>();
    public DbSet<OperationalNotificationRow> OperationalNotifications => Set<OperationalNotificationRow>();
    public DbSet<OutboxMessageRow> OutboxMessages => Set<OutboxMessageRow>();

    // Week 4 (additive): courier shipments API.
    public DbSet<CourierShipmentRow> CourierShipments => Set<CourierShipmentRow>();
    public DbSet<ShipmentScanRow> ShipmentScans => Set<ShipmentScanRow>();

    // Week 10: counter intakes from the Branch app's outbox, and processed Idempotency-Keys.
    public DbSet<CounterIntakeRow> CounterIntakes => Set<CounterIntakeRow>();
    public DbSet<IdempotencyKeyRow> IdempotencyKeys => Set<IdempotencyKeyRow>();

    /// <summary>
    /// Applies to every way the context is created (Web, API, design-time factory, tests): raw SQL in the idempotent
    /// migration script is wrapped in EXEC so the script can be re-run (ADR 0053). Normal migrations are unchanged.
    /// </summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.ReplaceService<IMigrationsSqlGenerator, IdempotentScriptMigrationsSqlGenerator>();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ApexPostDbContext).Assembly,
            type => type.Namespace == typeof(BranchRowConfiguration).Namespace);
        base.OnModelCreating(modelBuilder);
    }
}
