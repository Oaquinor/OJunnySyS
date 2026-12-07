using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed class AttachmentRetentionService(IAttachmentRetentionRepository repository)
{
    public Task<AttachmentRetentionPageDto> GetPageAsync(int page = 1, int pageSize = 25,
        CancellationToken cancellationToken = default) =>
        repository.GetPageAsync(Math.Max(1, page), Math.Clamp(pageSize, 10, 50), cancellationToken);

    public Task<IReadOnlyList<AttachmentLegalHoldEventDto>> GetLegalHoldHistoryAsync(RetentionAttachmentKind kind,
        Guid attachmentId, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(kind) || attachmentId == Guid.Empty)
            throw new DomainException("El adjunto seleccionado no es válido.");
        return repository.GetLegalHoldHistoryAsync(kind, attachmentId, cancellationToken);
    }

    public async Task<AttachmentRetentionArchiveFile> ExportArchiveAsync(RetentionAttachmentKind kind,
        Guid attachmentId, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(kind) || attachmentId == Guid.Empty)
            throw new DomainException("El adjunto seleccionado no es válido.");

        var source = await repository.GetArchiveSourceAsync(kind, attachmentId, cancellationToken);
        if (source.Kind != kind || source.Content is not { Length: > 0 and <= PrivateAttachmentFile.MaxFileBytes }
            || source.Content.Length != source.SizeBytes)
            throw new DomainException("El archivo no coincide con los metadatos de conservación.");

        var actualHash = Convert.ToHexStringLower(SHA256.HashData(source.Content));
        if (!string.Equals(actualHash, source.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new DomainException("La huella del archivo no coincide; la exportación se canceló.");

        var safeName = Path.GetFileName(source.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(safeName) || safeName is "." or "..") safeName = "documento.bin";
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            category = source.Kind.ToString(),
            documentNumber = source.ParentNumber,
            documentDate = source.DocumentDate,
            fileName = safeName,
            contentType = source.ContentType,
            sizeBytes = source.SizeBytes,
            sha256 = actualHash,
            uploadedAtUtc = source.UploadedAtUtc,
            exportedAtUtc = DateTimeOffset.UtcNow
        });

        await using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var fileEntry = archive.CreateEntry($"document/{safeName}", CompressionLevel.Optimal);
            await using (var entryStream = fileEntry.Open())
                await entryStream.WriteAsync(source.Content, cancellationToken);
            var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
            await using var manifestStream = manifestEntry.Open();
            await manifestStream.WriteAsync(manifest, cancellationToken);
        }

        return new AttachmentRetentionArchiveFile($"archivo-{attachmentId:N}.zip", output.ToArray());
    }

    public Task SetLegalHoldAsync(SetAttachmentLegalHoldRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Kind) || request.AttachmentId == Guid.Empty || request.ExpectedRevision < 1)
            throw new DomainException("El archivo o la revisión de conservación no es válido.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length is < 3 or > 500)
            throw new DomainException("El motivo debe tener entre 3 y 500 caracteres.");
        return repository.SetLegalHoldAsync(request with { Reason = request.Reason.Trim() }, cancellationToken);
    }
}
