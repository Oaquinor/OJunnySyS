using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class AttachmentRetentionArchiveTests
{
    [TestMethod]
    public async Task ExportArchive_IncludesHashVerifiedFileAndManifestWithSafeEntryName()
    {
        var bytes = Encoding.UTF8.GetBytes("contenido reservado de prueba");
        var source = new AttachmentRetentionArchiveSource(RetentionAttachmentKind.SupplierInvoice,
            "FAC-001", new DateOnly(2026, 1, 15), "../evidence.pdf", "application/pdf", bytes.Length,
            Convert.ToHexStringLower(SHA256.HashData(bytes)), DateTimeOffset.UtcNow, bytes);
        var service = new AttachmentRetentionService(new TestRepository(source));

        var attachmentId = Guid.NewGuid();
        var result = await service.ExportArchiveAsync(RetentionAttachmentKind.SupplierInvoice, attachmentId);
        using var archive = new ZipArchive(new MemoryStream(result.Content), ZipArchiveMode.Read);
        Assert.AreEqual("document/evidence.pdf", archive.Entries.Single(x => x.FullName.StartsWith("document/", StringComparison.Ordinal)).FullName);
        Assert.AreEqual("manifest.json", archive.Entries.Single(x => x.FullName == "manifest.json").FullName);
        using var file = new MemoryStream();
        await using (var entry = archive.GetEntry("document/evidence.pdf")!.Open()) await entry.CopyToAsync(file);
        CollectionAssert.AreEqual(bytes, file.ToArray());
        using var manifestReader = new StreamReader(archive.GetEntry("manifest.json")!.Open());
        var manifest = await manifestReader.ReadToEndAsync();
        StringAssert.Contains(manifest, "FAC-001");
        StringAssert.Contains(manifest, source.Sha256);
        Assert.AreEqual($"archivo-{attachmentId:N}.zip", result.FileName);
    }

    [TestMethod]
    public async Task ExportArchive_RejectsContentWhoseHashDoesNotMatchMetadata()
    {
        var bytes = Encoding.UTF8.GetBytes("contenido");
        var source = new AttachmentRetentionArchiveSource(RetentionAttachmentKind.ExpenseApproval,
            "GAS-001", new DateOnly(2026, 2, 1), "evidence.pdf", "application/pdf", bytes.Length,
            new string('0', 64), DateTimeOffset.UtcNow, bytes);
        var service = new AttachmentRetentionService(new TestRepository(source));

        await Assert.ThrowsExactlyAsync<DomainException>(() =>
            service.ExportArchiveAsync(RetentionAttachmentKind.ExpenseApproval, Guid.NewGuid()));
    }

    private sealed class TestRepository(AttachmentRetentionArchiveSource source) : IAttachmentRetentionRepository
    {
        public Task<AttachmentRetentionPageDto> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<AttachmentLegalHoldEventDto>> GetLegalHoldHistoryAsync(RetentionAttachmentKind kind,
            Guid attachmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<AttachmentRetentionArchiveSource> GetArchiveSourceAsync(RetentionAttachmentKind kind,
            Guid attachmentId, CancellationToken cancellationToken = default) => Task.FromResult(source);
        public Task SetLegalHoldAsync(SetAttachmentLegalHoldRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
