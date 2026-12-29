using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Customers;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Banking;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Features.CustomFields;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.IsActive, x.FirstName, x.LastName });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
        entity.Property(x => x.LastName).HasMaxLength(100);
        entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
        entity.Property(x => x.Phone).HasMaxLength(40);
        entity.Property(x => x.Company).HasMaxLength(160);
        entity.Property(x => x.TaxIdentifier).HasMaxLength(30);
        entity.Property(x => x.BillingAddress).HasMaxLength(240);
        entity.Property(x => x.City).HasMaxLength(100);
        entity.Property(x => x.Province).HasMaxLength(100);
        entity.Property(x => x.PostalCode).HasMaxLength(20);
        entity.Property(x => x.Notes).HasMaxLength(1000);
        entity.Property(x => x.LifetimeValue).HasPrecision(14, 2);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        }
}

public sealed class CustomFieldDefinitionConfiguration : IEntityTypeConfiguration<CustomFieldDefinition>
{
    public void Configure(EntityTypeBuilder<CustomFieldDefinition> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.EntityType, x.Code }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.EntityType, x.IsActive, x.Name });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.EntityType).HasConversion<int>();
        entity.Property(x => x.Code).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.DataType).HasConversion<int>();
        entity.Property(x => x.OptionsJson).HasMaxLength(5000);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        }
}

public sealed class CustomFieldValueConfiguration : IEntityTypeConfiguration<CustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CustomFieldValue> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.EntityType, x.RecordId, x.DefinitionId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.DefinitionId, x.RecordId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CustomFieldDefinition>().WithMany().HasForeignKey(x => new { x.TenantId, x.DefinitionId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.EntityType).HasConversion<int>();
        entity.Property(x => x.Value).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken();
        }
}

public sealed class CustomerContactConfiguration : IEntityTypeConfiguration<CustomerContact>
{
    public void Configure(EntityTypeBuilder<CustomerContact> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.IsActive, x.Name });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
        entity.Property(x => x.Role).HasMaxLength(100);
        entity.Property(x => x.Email).HasMaxLength(254);
        entity.Property(x => x.Phone).HasMaxLength(40);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        }
}

public sealed class CustomerTagConfiguration : IEntityTypeConfiguration<CustomerTag>
{
    public void Configure(EntityTypeBuilder<CustomerTag> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Name).HasMaxLength(40).IsRequired();
        entity.Property(x => x.NormalizedName).HasMaxLength(40).IsRequired();
        entity.Property(x => x.Color).HasConversion<int>();
        }
}

public sealed class CustomerTagAssignmentConfiguration : IEntityTypeConfiguration<CustomerTagAssignment>
{
    public void Configure(EntityTypeBuilder<CustomerTagAssignment> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CustomerTagId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.CustomerTagId, x.CustomerId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<CustomerTag>().WithMany().HasForeignKey(x => x.CustomerTagId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CustomerSegmentConfiguration : IEntityTypeConfiguration<CustomerSegment>
{
    public void Configure(EntityTypeBuilder<CustomerSegment> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.NormalizedName }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.RequiredTagId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CustomerTag>().WithMany().HasForeignKey(x => x.RequiredTagId).OnDelete(DeleteBehavior.SetNull);

        entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
        entity.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
        entity.Property(x => x.MinimumLifetimeValue).HasPrecision(14, 2);
        entity.Property(x => x.MaximumLifetimeValue).HasPrecision(14, 2);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        }
}

public sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.FiscalNcf }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.SalesQuoteId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.ParkedSaleId }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SalesQuote>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesQuoteId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ParkedSale>().WithMany().HasForeignKey(x => new { x.TenantId, x.ParkedSaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.PriceListId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Origin).HasConversion<int>();
        entity.Property(x => x.FiscalNcfType).HasMaxLength(3);
        entity.Property(x => x.FiscalNcf).HasMaxLength(11);
        entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.IdempotencyKey).IsRequired(false);
        entity.Property(x => x.CustomerName).HasMaxLength(220).IsRequired();
        entity.Property(x => x.SellerName).HasMaxLength(160);
        entity.Property(x => x.PriceListName).HasMaxLength(80);
        entity.HasIndex(x => new { x.TenantId, x.SellerUserId, x.CreatedAtUtc });
        entity.Property(x => x.Subtotal).HasPrecision(14, 2);
        entity.Ignore(x => x.GrossSubtotal);
        entity.Ignore(x => x.DiscountAmount);
        entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        entity.Property(x => x.Total).HasPrecision(14, 2);
        entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.SetNull);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasMany<SaleLine>(nameof(Sale.Lines)).WithOne().HasForeignKey(line => line.SaleId).OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(nameof(Sale.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        entity.HasMany<SalePayment>(nameof(Sale.Payments)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Navigation(nameof(Sale.Payments)).UsePropertyAccessMode(PropertyAccessMode.Field);
        entity.HasMany<CustomerReceipt>(nameof(Sale.Receipts)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Navigation(nameof(Sale.Receipts)).UsePropertyAccessMode(PropertyAccessMode.Field);
        entity.HasMany<SaleReturn>(nameof(Sale.Returns)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Navigation(nameof(Sale.Returns)).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
}

public sealed class ParkedSaleConfiguration : IEntityTypeConfiguration<ParkedSale>
{
    public void Configure(EntityTypeBuilder<ParkedSale> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.RegisterCode, x.Status, x.CreatedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PriceList>().WithMany().HasForeignKey(x => new { x.TenantId, x.PriceListId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        entity.Property(x => x.CustomerName).HasMaxLength(220).IsRequired();
        entity.Property(x => x.SellerName).HasMaxLength(160);
        entity.Property(x => x.IntentSchemaVersion).HasDefaultValue(0);
        entity.Property(x => x.PriceListName).HasMaxLength(80);
        entity.Property(x => x.PaymentMethod).HasConversion<int?>();
        entity.Property(x => x.FiscalNcfType).HasMaxLength(3);
        entity.Property(x => x.EstimatedTotal).HasPrecision(18, 2);
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        entity.HasMany<ParkedSaleLine>(nameof(ParkedSale.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.ParkedSaleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(nameof(ParkedSale.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
}

public sealed class ParkedSaleLineConfiguration : IEntityTypeConfiguration<ParkedSaleLine>
{
    public void Configure(EntityTypeBuilder<ParkedSaleLine> entity)
    {
        entity.Property(x => x.Quantity).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.ParkedSaleId });
        entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
        entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        entity.Property(x => x.UnitPriceSnapshot).HasPrecision(18, 2);
        entity.Property(x => x.TaxRateSnapshot).HasPrecision(8, 6);
        }
}

public sealed class SalesQuoteConfiguration : IEntityTypeConfiguration<SalesQuote>
{
    public void Configure(EntityTypeBuilder<SalesQuote> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.Status, x.ValidUntil });
        entity.HasIndex(x => new { x.TenantId, x.ConvertedSaleId }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.ConvertedSaleId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
        entity.Property(x => x.CustomerName).HasMaxLength(220).IsRequired();
        entity.Property(x => x.Notes).HasMaxLength(1000);
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.Subtotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        entity.Property(x => x.Total).HasPrecision(14, 2);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        entity.HasMany<SalesQuoteLine>(nameof(SalesQuote.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.SalesQuoteId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(nameof(SalesQuote.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
}

public sealed class SalesQuoteLineConfiguration : IEntityTypeConfiguration<SalesQuoteLine>
{
    public void Configure(EntityTypeBuilder<SalesQuoteLine> entity)
    {
        entity.Property(x => x.Quantity).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.SalesQuoteId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
        entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
        entity.Property(x => x.LineTotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        entity.Ignore(x => x.TaxAmount);
        }
}

public sealed class SaleReturnConfiguration : IEntityTypeConfiguration<SaleReturn>
{
    public void Configure(EntityTypeBuilder<SaleReturn> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.FiscalNcf }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.SaleId, x.CreatedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        entity.Property(x => x.FiscalNcf).HasMaxLength(11);
        entity.Property(x => x.ModifiedFiscalNcf).HasMaxLength(11);
        entity.Property(x => x.PaymentMethodName).HasMaxLength(80);
        entity.Property(x => x.Subtotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        entity.Property(x => x.Total).HasPrecision(14, 2);
        entity.Property(x => x.ReceivableCredit).HasPrecision(14, 2);
        entity.Property(x => x.RefundAmount).HasPrecision(14, 2);
        entity.HasMany<SaleReturnLine>(nameof(SaleReturn.Lines)).WithOne().HasForeignKey(x => new { x.TenantId, x.SaleReturnId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Navigation(nameof(SaleReturn.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
}

public sealed class SaleReturnLineConfiguration : IEntityTypeConfiguration<SaleReturnLine>
{
    public void Configure(EntityTypeBuilder<SaleReturnLine> entity)
    {
        entity.Property(x => x.Quantity).HasPrecision(18, 4);
        entity.Property(x => x.CostedQuantity).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.SaleLineId });
        entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SaleLine>().WithMany().HasForeignKey(x => x.SaleLineId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
        entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
        entity.Property(x => x.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        entity.Property(x => x.DiscountAmount).HasPrecision(14, 2).HasDefaultValue(0m);
        entity.Property(x => x.UnitCost).HasPrecision(14, 4);
        entity.Property(x => x.LineTotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        entity.Property(x => x.CostTotal).HasPrecision(14, 2);
        }
}

public sealed class CustomerReceiptConfiguration : IEntityTypeConfiguration<CustomerReceipt>
{
    public void Configure(EntityTypeBuilder<CustomerReceipt> entity)
    {
        entity.HasIndex(x => new { x.TenantId, x.ReversesReceiptId }).IsUnique();
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.CreatedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Amount).HasPrecision(14, 2);
        entity.Property(x => x.MethodName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.MethodType).HasConversion<int>();
        entity.Property(x => x.Reference).HasMaxLength(120);
        entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
        }
}

public sealed class CustomerAdvanceConfiguration : IEntityTypeConfiguration<CustomerAdvance>
{
    public void Configure(EntityTypeBuilder<CustomerAdvance> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.CustomerId, x.IssuedOn });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.CustomerName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
        entity.Property(x => x.MethodName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.MethodType).HasConversion<int>();
        entity.Property(x => x.Amount).HasPrecision(14, 2);
        entity.Property(x => x.Reference).HasMaxLength(120);
        entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        }
}

public sealed class CustomerAdvanceApplicationConfiguration : IEntityTypeConfiguration<CustomerAdvanceApplication>
{
    public void Configure(EntityTypeBuilder<CustomerAdvanceApplication> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.CustomerAdvanceId });
        entity.HasIndex(x => new { x.TenantId, x.SaleId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CustomerAdvance>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerAdvanceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Amount).HasPrecision(14, 2);
        entity.Property(x => x.RequestFingerprint).HasMaxLength(256).IsRequired();
        }
}

public sealed class SaleLineConfiguration : IEntityTypeConfiguration<SaleLine>
{
    public void Configure(EntityTypeBuilder<SaleLine> entity)
    {
        entity.Property(x => x.Quantity).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
        entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
        entity.Property(x => x.UnitPrice).HasPrecision(12, 2);
        entity.Property(x => x.CatalogUnitPrice).HasPrecision(12, 2);
        entity.Property(x => x.ManualPriceReason).HasMaxLength(300);
        entity.Property(x => x.ManualPriceCurrency).HasMaxLength(3);
        entity.Property(x => x.DiscountPercent).HasPrecision(5, 2).HasDefaultValue(0m);
        entity.Property(x => x.DiscountAmount).HasPrecision(14, 2).HasDefaultValue(0m);
        entity.Property(x => x.UnitCost).HasPrecision(14, 4).HasDefaultValue(0m);
        entity.Property(x => x.UncostedQuantity).HasPrecision(18, 4).HasDefaultValue(0m);
        entity.Ignore(x => x.GrossLineTotal);
        entity.Ignore(x => x.CostedQuantity);
        entity.Property(x => x.LineTotal).HasPrecision(14, 2);
        entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        entity.Ignore(x => x.TaxAmount);
        }
}

public sealed class SalePaymentConfiguration : IEntityTypeConfiguration<SalePayment>
{
    public void Configure(EntityTypeBuilder<SalePayment> entity)
    {
        entity.Property(x => x.CashReceived).HasPrecision(14, 2);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.SaleId });
        entity.HasIndex(x => new { x.TenantId, x.PaymentMethodId, x.Type });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<TenantPaymentMethod>().WithMany().HasForeignKey(x => new { x.TenantId, x.PaymentMethodId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<BankAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.BankAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.MethodName).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Reference).HasMaxLength(120);
        entity.Property(x => x.BankAccountName).HasMaxLength(120);
        entity.Property(x => x.Type).HasConversion<int>();
        entity.Property(x => x.Amount).HasPrecision(14, 2);
        }
}
