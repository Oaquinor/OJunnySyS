using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class AttachmentRetentionEndpoints
{
    public static void MapAttachmentRetentionEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/document-retention/{kind}/{attachmentId:guid}/archive",
            async (string kind, Guid attachmentId, AttachmentRetentionService retention, AuditLogService audit,
                HttpContext context, CancellationToken cancellationToken) =>
            {
                if (!Enum.TryParse<RetentionAttachmentKind>(kind, ignoreCase: true, out var attachmentKind)
                    || !Enum.IsDefined(attachmentKind))
                    return Results.NotFound();

                try
                {
                    var archive = await retention.ExportArchiveAsync(attachmentKind, attachmentId, cancellationToken);
                    var auditKind = attachmentKind switch
                    {
                        RetentionAttachmentKind.SupplierInvoice => PrivateAttachmentKind.SupplierInvoice,
                        RetentionAttachmentKind.ExpenseApproval => PrivateAttachmentKind.ExpenseApproval,
                        _ => throw new DomainException("El tipo de comprobante no es válido.")
                    };
                    await audit.RecordPrivateAttachmentReadAsync(new PrivateAttachmentReadRequest(
                        attachmentId, auditKind, context.TraceIdentifier, IsArchiveExport: true), cancellationToken);
                    context.Response.Headers.CacheControl = "private, no-store";
                    context.Response.Headers.XContentTypeOptions = "nosniff";
                    return Results.File(archive.Content, "application/zip", archive.FileName, enableRangeProcessing: false);
                }
                catch (DomainException) { return Results.NotFound(); }
            })
            .RequireAuthorization("DocumentRetentionManage");
    }
}
