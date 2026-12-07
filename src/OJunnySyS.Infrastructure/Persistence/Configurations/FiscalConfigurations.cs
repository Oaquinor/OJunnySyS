using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OJunnySyS.Domain.Fiscal;
using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Tenancy;
using OJunnySyS.Infrastructure.Identity;
namespace OJunnySyS.Infrastructure.Persistence.Configurations;

public sealed class NcfSequenceConfiguration : IEntityTypeConfiguration<NcfSequence>
{
    public void Configure(EntityTypeBuilder<NcfSequence> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.Type, x.IsActive, x.ValidThrough });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Type).HasMaxLength(3).IsRequired();
        entity.Property(x => x.FirstNumber).HasColumnType("bigint");
        entity.Property(x => x.LastNumber).HasColumnType("bigint");
        entity.Property(x => x.NextNumber).HasColumnType("bigint");
        entity.Property(x => x.ValidThrough).HasColumnType("date");
        entity.Property(x => x.IsActive).HasDefaultValue(true);
        entity.Ignore(x => x.IsExhausted);
        entity.Ignore(x => x.Remaining);

    }
}

public sealed class ElectronicFiscalDocumentConfiguration : IEntityTypeConfiguration<ElectronicFiscalDocument>
{
    public void Configure(EntityTypeBuilder<ElectronicFiscalDocument> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.SaleId });
        entity.HasIndex(x => new { x.TenantId, x.SaleReturnId }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.ENcf }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.Status, x.SubmittedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Sale>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SaleReturn>().WithMany().HasForeignKey(x => new { x.TenantId, x.SaleReturnId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.DocumentType).HasMaxLength(2).IsRequired();
        entity.Property(x => x.ENcf).HasMaxLength(13).IsRequired();
        entity.Property(x => x.Environment).HasMaxLength(16).IsRequired();
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.IsConsumerSummary).HasDefaultValue(false);
        entity.Property(x => x.UnsignedXml).HasColumnType("longtext").IsRequired();
        entity.Property(x => x.SignedXml).HasColumnType("longtext");
        entity.Property(x => x.SubmissionXml).HasColumnType("longtext");
        entity.Property(x => x.TrackId).HasMaxLength(120);
        entity.Property(x => x.ResponseCode).HasMaxLength(80);
        entity.Property(x => x.ResponseMessage).HasMaxLength(2000);

    }
}

public sealed class ElectronicFiscalProfileConfiguration : IEntityTypeConfiguration<ElectronicFiscalProfile>
{
    public void Configure(EntityTypeBuilder<ElectronicFiscalProfile> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => x.TenantId).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.Environment).HasConversion<int>();
        entity.Property(x => x.EncryptedCertificate).HasColumnType("longtext").IsRequired();
        entity.Property(x => x.EncryptedCertificatePassword).HasMaxLength(4096).IsRequired();
        entity.Property(x => x.CertificateThumbprint).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}

public sealed class ReceivedElectronicFiscalDocumentConfiguration : IEntityTypeConfiguration<ReceivedElectronicFiscalDocument>
{
    public void Configure(EntityTypeBuilder<ReceivedElectronicFiscalDocument> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.XmlSha256 }).IsUnique();
        entity.HasIndex(x => new { x.TenantId, x.DocumentType, x.IssuerRnc, x.ElectronicNcf, x.ReceivedAtUtc });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ElectronicFiscalDocument>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.RelatedIssuedDocumentId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.DocumentType).HasMaxLength(5).IsRequired();
        entity.Property(x => x.IssuerRnc).HasMaxLength(11).IsRequired();
        entity.Property(x => x.BuyerRnc).HasMaxLength(11).IsRequired();
        entity.Property(x => x.ElectronicNcf).HasMaxLength(13).IsRequired();
        entity.Property(x => x.XmlSha256).HasMaxLength(64).IsRequired();
        entity.Property(x => x.RelatedIssuedDocumentId);
        entity.Property(x => x.SignedXml).HasColumnType("longtext").IsRequired();
        entity.Property(x => x.SignedAcknowledgementXml).HasColumnType("longtext");
        entity.Property(x => x.ReceivedAtUtc).IsRequired();

    }
}

public sealed class ElectronicFiscalSequenceConfiguration : IEntityTypeConfiguration<ElectronicFiscalSequence>
{
    public void Configure(EntityTypeBuilder<ElectronicFiscalSequence> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.DocumentType, x.IsActive, x.ValidThrough });
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.DocumentType).HasMaxLength(2).IsRequired();
        entity.Property(x => x.FirstNumber).HasColumnType("bigint");
        entity.Property(x => x.LastNumber).HasColumnType("bigint");
        entity.Property(x => x.NextNumber).HasColumnType("bigint");
        entity.Property(x => x.ValidThrough).HasColumnType("date");
        entity.Property(x => x.IsActive).HasDefaultValue(true);
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);
        entity.Ignore(x => x.IsExhausted);
        entity.Ignore(x => x.Remaining);

    }
}

public sealed class ElectronicFiscalCertificationAttemptConfiguration : IEntityTypeConfiguration<ElectronicFiscalCertificationAttempt>
{
    public void Configure(EntityTypeBuilder<ElectronicFiscalCertificationAttempt> entity)
    {
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.TenantId, x.TrackId });
        entity.HasIndex(x => new { x.TenantId, x.XmlSha256 }).IsUnique();
        entity.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.ScenarioName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.DocumentType).HasMaxLength(5).IsRequired();
        entity.Property(x => x.XmlSha256).HasMaxLength(64).IsRequired();
        entity.Property(x => x.TrackId).HasMaxLength(120);
        entity.Property(x => x.ResponseCode).HasMaxLength(80);
        entity.Property(x => x.ResponseMessage).HasMaxLength(2000);
        entity.Property(x => x.Status).HasConversion<int>();
        entity.Property(x => x.Revision).IsConcurrencyToken().HasDefaultValue(0L);

    }
}
