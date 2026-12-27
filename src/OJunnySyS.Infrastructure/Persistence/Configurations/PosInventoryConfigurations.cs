using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Banking;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class CashSessionConfiguration : IEntityTypeConfiguration<CashSession>
{
    public void Configure(EntityTypeBuilder<CashSession> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.RegisterCode, x.Status });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PosRegister>().WithMany().HasForeignKey(x => new { x.TenantId, x.RegisterCode })
            .HasPrincipalKey(x => new { x.TenantId, x.Code }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        entity.Property(x => x.OpeningFloat).HasPrecision(14, 2);
        entity.Property(x => x.ExpectedCash).HasPrecision(14, 2);
        entity.Property(x => x.CountedCash).HasPrecision(14, 2);

    }
}

public sealed class PosRegisterConfiguration : IEntityTypeConfiguration<PosRegister>
{
    public void Configure(EntityTypeBuilder<PosRegister> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Code });
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DefaultSellerUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultPriceListId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CostCenter>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultCostCenterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefaultPaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
        entity.Property(x => x.SaleNumberPrefix).HasMaxLength(48).IsRequired();
        entity.Property(x => x.ReturnNumberPrefix).HasMaxLength(48).IsRequired();
        entity.Property(x => x.CashReceiptNumberPrefix).HasMaxLength(48).IsRequired();
        entity.Property(x => x.CashExpenseNumberPrefix).HasMaxLength(48).IsRequired();
        entity.Property(x => x.ReceiptLegalName).HasMaxLength(120);
        entity.Property(x => x.ReceiptTaxIdentifier).HasMaxLength(50);
        entity.Property(x => x.ReceiptBusinessPhone).HasMaxLength(40);
        entity.Property(x => x.ReceiptBusinessAddress).HasMaxLength(240);
        entity.Property(x => x.ReceiptHeader).HasMaxLength(500);
        entity.Property(x => x.ReceiptFooter).HasMaxLength(500);
        entity.OwnsOne(x => x.ReceiptLayout, layout =>
        {
            layout.Property(x => x.PaperWidthMm).HasColumnName("ReceiptLayoutPaperWidthMm");
            layout.Property(x => x.Design).HasColumnName("ReceiptLayoutDesign").HasMaxLength(16);
            layout.Property(x => x.CompactLineSpacing).HasColumnName("ReceiptLayoutCompactLineSpacing");
            layout.Property(x => x.FontFamily).HasColumnName("ReceiptLayoutFontFamily").HasMaxLength(16);
            layout.Property(x => x.FontSize).HasColumnName("ReceiptLayoutFontSize");
            layout.Property(x => x.MarginLeftMm).HasColumnName("ReceiptLayoutMarginLeftMm");
            layout.Property(x => x.MarginRightMm).HasColumnName("ReceiptLayoutMarginRightMm");
            layout.Property(x => x.ShowCustomer).HasColumnName("ReceiptLayoutShowCustomer");
            layout.Property(x => x.ShowSku).HasColumnName("ReceiptLayoutShowSku");
            layout.Property(x => x.ShowTax).HasColumnName("ReceiptLayoutShowTax");
            layout.Property(x => x.ShowUnitPrice).HasColumnName("ReceiptLayoutShowUnitPrice");
            layout.Property(x => x.ShowLineTotals).HasColumnName("ReceiptLayoutShowLineTotals");
            layout.Ignore(x => x.HasOverrides);
        });
        entity.Navigation(x => x.ReceiptLayout).IsRequired();
        entity.Property(x => x.SaleNextNumber).HasDefaultValue(1L);
        entity.Property(x => x.ReturnNextNumber).HasDefaultValue(1L);
        entity.Property(x => x.CashReceiptNextNumber).HasDefaultValue(1L);
        entity.Property(x => x.CashExpenseNextNumber).HasDefaultValue(1L);
        entity.Property(x => x.NumberWidth).HasDefaultValue(6);
        entity.HasIndex(x => new { x.TenantId, x.DefaultSellerUserId });
        entity.HasIndex(x => new { x.TenantId, x.DefaultPriceListId });
        entity.HasIndex(x => new { x.TenantId, x.DefaultCostCenterId });
        entity.HasIndex(x => new { x.TenantId, x.DefaultPaymentMethodId });
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        entity.Navigation(x => x.AuthorizedUsers).HasField("_authorizedUsers").UsePropertyAccessMode(PropertyAccessMode.Field);
        entity.Navigation(x => x.PaymentDestinations).HasField("_paymentDestinations").UsePropertyAccessMode(PropertyAccessMode.Field);

    }
}

public sealed class PosRegisterUserConfiguration : IEntityTypeConfiguration<PosRegisterUser>
{
    public void Configure(EntityTypeBuilder<PosRegisterUser> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.RegisterId, x.UserId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.UserId, x.RegisterId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PosRegister>().WithMany(x => x.AuthorizedUsers)
            .HasForeignKey(x => new { x.TenantId, x.RegisterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

    }
}

public sealed class PosRegisterPaymentDestinationConfiguration : IEntityTypeConfiguration<PosRegisterPaymentDestination>
{
    public void Configure(EntityTypeBuilder<PosRegisterPaymentDestination> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.RegisterId, x.PaymentMethodId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.BankAccountId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PosRegister>().WithMany(x => x.PaymentDestinations)
            .HasForeignKey(x => new { x.TenantId, x.RegisterId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<BankAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.BankAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

    }
}

public sealed class PosOfflineDeviceConfiguration : IEntityTypeConfiguration<PosOfflineDevice>
{
    public void Configure(EntityTypeBuilder<PosOfflineDevice> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.DeviceId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.UserId, x.IsActive });
        entity.HasIndex(x => new { x.TenantId, x.UserId, x.Fingerprint }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Label).HasMaxLength(80).IsRequired();
        entity.Property(x => x.PublicKey).HasMaxLength(1024).IsRequired();
        entity.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);

    }
}

public sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasAlternateKey(x => new { x.TenantId, x.Code });
        entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class WarehouseStockConfiguration : IEntityTypeConfiguration<WarehouseStock>
{
    public void Configure(EntityTypeBuilder<WarehouseStock> entity)
    {
        entity.Property(x => x.Quantity).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.ProductId }).IsUnique();
        entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class InventoryAdjustmentConfiguration : IEntityTypeConfiguration<InventoryAdjustment>
{
    public void Configure(EntityTypeBuilder<InventoryAdjustment> entity)
    {
        entity.Property(x => x.QuantityDelta).HasPrecision(18, 4);
        entity.Property(x => x.CountedQuantity).HasPrecision(18, 4);
        entity.Property(x => x.BalanceBefore).HasPrecision(18, 4);
        entity.Property(x => x.BalanceAfter).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.CreatedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.CounterAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
        entity.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        entity.Property(x => x.ProductSku).HasMaxLength(40).IsRequired();
        entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.WarehouseName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.ActorName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.CountedQuantity);
        entity.Property(x => x.UnitCost).HasPrecision(14, 4);
        entity.Property(x => x.ValuationAmount).HasPrecision(14, 2);
        entity.Property(x => x.Reason).HasMaxLength(240).IsRequired();
        entity.Property(x => x.CounterAccountCode).HasMaxLength(20).IsRequired();
        entity.Property(x => x.CounterAccountName).HasMaxLength(120).IsRequired();
        entity.Property(x => x.JournalEntryNumber).HasMaxLength(40);

    }
}
