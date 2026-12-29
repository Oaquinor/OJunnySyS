using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Accounting;
using OJunnySyS.Domain.Banking;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Name });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.TaxIdentifier).HasMaxLength(40);
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.Revision).IsConcurrencyToken();
        
    }
}

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseRequestId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Number).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(100);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.HasOne<PurchaseRequest>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseRequestId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany<PurchaseOrderLine>(nameof(PurchaseOrder.Lines)).WithOne()
                .HasForeignKey(line => new { line.TenantId, line.PurchaseOrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(PurchaseOrder.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        
    }
}

public sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> entity)
    {
        entity.Property(x => x.ReceivedQuantity).HasPrecision(18, 4);
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitCost).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
        
    }
}

public sealed class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Justification).HasMaxLength(1000);
            entity.Property(x => x.DecisionNote).HasMaxLength(500);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.Revision).IsConcurrencyToken();
            entity.HasMany<PurchaseRequestLine>(nameof(PurchaseRequest.Lines)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.PurchaseRequestId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(PurchaseRequest.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        
    }
}

public sealed class PurchaseRequestLineConfiguration : IEntityTypeConfiguration<PurchaseRequestLine>
{
    public void Configure(EntityTypeBuilder<PurchaseRequestLine> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.PurchaseRequestId });
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.EstimatedUnitCost).HasPrecision(12, 2);
        
    }
}

public sealed class SupplierInvoiceConfiguration : IEntityTypeConfiguration<SupplierInvoice>
{
    public void Configure(EntityTypeBuilder<SupplierInvoice> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.InvoiceNumber }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.PurchaseOrderNumber).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.InvoiceNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(160);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.HasMany<SupplierInvoiceLine>(nameof(SupplierInvoice.Lines)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SupplierInvoice.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasMany<SupplierInvoiceAttachment>(nameof(SupplierInvoice.Attachments)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SupplierInvoice.Attachments)).UsePropertyAccessMode(PropertyAccessMode.Field);
        
    }
}

public sealed class SupplierInvoiceAttachmentConfiguration : IEntityTypeConfiguration<SupplierInvoiceAttachment>
{
    public void Configure(EntityTypeBuilder<SupplierInvoiceAttachment> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.Property(x => x.FileName).HasMaxLength(180).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SizeBytes).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.LegalHoldReason).HasMaxLength(500);
            entity.Property(x => x.LegalHoldReleaseReason).HasMaxLength(500);
            entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        
    }
}

public sealed class SupplierInvoiceAttachmentContentConfiguration : IEntityTypeConfiguration<SupplierInvoiceAttachmentContent>
{
    public void Configure(EntityTypeBuilder<SupplierInvoiceAttachmentContent> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.AttachmentId }).IsUnique();
            entity.Property(x => x.Content).HasColumnType("longblob").IsRequired();
            entity.HasOne<SupplierInvoiceAttachment>().WithOne().HasForeignKey<SupplierInvoiceAttachmentContent>(
                    x => new { x.TenantId, x.AttachmentId })
                .HasPrincipalKey<SupplierInvoiceAttachment>(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        
    }
}

public sealed class SupplierInvoiceLineConfiguration : IEntityTypeConfiguration<SupplierInvoiceLine>
{
    public void Configure(EntityTypeBuilder<SupplierInvoiceLine> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.SupplierInvoiceId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderLineId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitCost).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        
    }
}

public sealed class SupplierCreditNoteConfiguration : IEntityTypeConfiguration<SupplierCreditNote>
{
    public void Configure(EntityTypeBuilder<SupplierCreditNote> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.CreditNoteNumber }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.PurchaseOrderNumber).HasMaxLength(64).IsRequired();
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.InvoiceNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.CreditNoteNumber).HasMaxLength(100).IsRequired();
            entity.Property(x => x.RequestFingerprint).HasMaxLength(12000).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(160);
            entity.Property(x => x.Subtotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
            entity.Property(x => x.Total).HasPrecision(14, 2);
            entity.Property(x => x.AppliedToInvoiceAmount).HasPrecision(14, 2);
            entity.Property(x => x.UnappliedAmount).HasPrecision(14, 2);
            entity.HasMany<SupplierCreditNoteLine>(nameof(SupplierCreditNote.Lines)).WithOne()
                .HasForeignKey(x => new { x.TenantId, x.SupplierCreditNoteId }).HasPrincipalKey(x => new { x.TenantId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(nameof(SupplierCreditNote.Lines)).UsePropertyAccessMode(PropertyAccessMode.Field);
        
    }
}

public sealed class SupplierCreditNoteLineConfiguration : IEntityTypeConfiguration<SupplierCreditNoteLine>
{
    public void Configure(EntityTypeBuilder<SupplierCreditNoteLine> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.SupplierCreditNoteId });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceLineId });
            entity.HasOne<SupplierInvoiceLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId, x.SupplierInvoiceLineId })
                .HasPrincipalKey(x => new { x.TenantId, x.SupplierInvoiceId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderLineId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.UnitCost).HasPrecision(12, 2);
            entity.Property(x => x.LineTotal).HasPrecision(14, 2);
            entity.Property(x => x.TaxRate).HasPrecision(5, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(14, 2);
        
    }
}

public sealed class SupplierCreditApplicationConfiguration : IEntityTypeConfiguration<SupplierCreditApplication>
{
    public void Configure(EntityTypeBuilder<SupplierCreditApplication> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierCreditNoteId });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierCreditNote>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierCreditNoteId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(256).IsRequired();
        
    }
}

public sealed class SupplierAdvanceConfiguration : IEntityTypeConfiguration<SupplierAdvance>
{
    public void Configure(EntityTypeBuilder<SupplierAdvance> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.TenantId, x.Id });
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierId, x.IssuedOn });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PaidByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.SupplierName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Number).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.Method).HasConversion<int>();
            entity.Property(x => x.Reference).HasMaxLength(100);
            entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();
        
    }
}

public sealed class SupplierAdvanceApplicationConfiguration : IEntityTypeConfiguration<SupplierAdvanceApplication>
{
    public void Configure(EntityTypeBuilder<SupplierAdvanceApplication> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.SupplierAdvanceId });
            entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierAdvance>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierAdvanceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Amount).HasPrecision(14, 2);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(256).IsRequired();
        
    }
}

public sealed class PurchaseReceiptBatchConfiguration : IEntityTypeConfiguration<PurchaseReceiptBatch>
{
    public void Configure(EntityTypeBuilder<PurchaseReceiptBatch> entity)
    {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.RequestFingerprint).HasMaxLength(12000).IsRequired();
        
    }
}

public sealed class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> entity)
    {
        entity.Property(x => x.QuantityDelta).HasPrecision(18, 4);
        entity.Property(x => x.UnitCostSnapshot).HasPrecision(14, 4);
        entity.Property(x => x.CostedQuantitySnapshot).HasPrecision(18, 4);
        entity.Property(x => x.ValuationAmountSnapshot).HasPrecision(14, 2);
        entity.Property(x => x.BalanceAfter).HasPrecision(18, 4);
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.WarehouseId, x.ProductId, x.CreatedAtUtc });
            entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.WarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
        
    }
}

public sealed class SupplierPaymentConfiguration : IEntityTypeConfiguration<SupplierPayment>
{
    public void Configure(EntityTypeBuilder<SupplierPayment> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.SupplierInvoiceId });
        entity.HasIndex(x => new { x.TenantId, x.LedgerAccountId });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PurchaseOrder>().WithMany(nameof(PurchaseOrder.Payments)).HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SupplierInvoice>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierInvoiceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PaidByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<CashSession>().WithMany().HasForeignKey(x => x.CashSessionId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ChartAccount>().WithMany().HasForeignKey(x => new { x.TenantId, x.LedgerAccountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Amount).HasPrecision(14, 2);
        entity.Property(x => x.Method).HasConversion<int>();
        entity.Property(x => x.Reference).HasMaxLength(100);
        entity.Property(x => x.RegisterCode).HasMaxLength(40).IsRequired();

    }
}
