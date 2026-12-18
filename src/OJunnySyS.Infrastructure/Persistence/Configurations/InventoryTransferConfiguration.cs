using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Catalog;
using OJunnySyS.Domain.Inventory;
using OJunnySyS.Domain.Pos;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;

namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class InventoryTransferConfiguration : IEntityTypeConfiguration<InventoryTransfer>
{
    public void Configure(EntityTypeBuilder<InventoryTransfer> entity)
    {
        entity.Property(x => x.Quantity).HasPrecision(18, 4);
        entity.Property(x => x.SourceBalance).HasPrecision(18, 4);
        entity.Property(x => x.DestinationBalance).HasPrecision(18, 4);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        entity.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceWarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => new { x.TenantId, x.DestinationWarehouseId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
