using System.Text;
using Microsoft.AspNetCore.Mvc;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Application.Services;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Web.Endpoints;

public static class DgiiIncomingFiscalEndpoints
{
    private const long MaximumXmlBytes = 2_000_000;
    private const long MaximumRequestBytes = 2_200_000;

    public static IEndpointRouteBuilder MapDgiiIncomingFiscalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/fe/recepcion/api/ecf", (HttpRequest request,
            DgiiIncomingFiscalReceptionService service, CancellationToken cancellationToken) =>
            ReceiveAsync(request, service, isCommercialApproval: false, cancellationToken))
            .WithMetadata(new RequestSizeLimitAttribute(MaximumRequestBytes),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaximumRequestBytes });

        endpoints.MapPost("/fe/aprobacioncomercial/api/ecf", (HttpRequest request,
            DgiiIncomingFiscalReceptionService service, CancellationToken cancellationToken) =>
            ReceiveAsync(request, service, isCommercialApproval: true, cancellationToken))
            .WithMetadata(new RequestSizeLimitAttribute(MaximumRequestBytes),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaximumRequestBytes });
        return endpoints;
    }

    public static IEndpointRouteBuilder MapDgiiIncomingFiscalManagementEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1/electronic-fiscal/incoming").RequireAuthorization("PurchasingWrite");
        api.MapGet("", async (int? limit, DgiiIncomingFiscalDocumentService service,
            HttpContext context, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "private, no-store";
            return Results.Ok(await service.GetRecentAsync(limit ?? 100, ct));
        });
        api.MapGet("{id:guid}/document", async (Guid id, DgiiIncomingFiscalDocumentService service,
            AuditLogService audit, HttpContext context, CancellationToken ct) =>
        {
            var document = await service.GetDocumentAsync(id, ct);
            if (document is null) return Results.NotFound();
            await audit.RecordSensitiveReadAsync(new(id, SensitiveReadKind.IncomingFiscalDocument, context.TraceIdentifier), ct);
            context.Response.Headers.CacheControl = "private, no-store";
            return Results.File(Encoding.UTF8.GetBytes(document.SignedXml), "application/xml; charset=utf-8",
                $"{document.ElectronicNcf}.xml");
        });
        api.MapGet("{id:guid}/acknowledgement", async (Guid id, DgiiIncomingFiscalDocumentService service,
            AuditLogService audit, HttpContext context, CancellationToken ct) =>
        {
            var document = await service.GetDocumentAsync(id, ct);
            if (document?.SignedAcknowledgementXml is not { } acknowledgement) return Results.NotFound();
            await audit.RecordSensitiveReadAsync(new(id, SensitiveReadKind.IncomingFiscalAcknowledgement, context.TraceIdentifier), ct);
            context.Response.Headers.CacheControl = "private, no-store";
            return Results.File(Encoding.UTF8.GetBytes(acknowledgement), "application/xml; charset=utf-8",
                $"ARECF-{document.ElectronicNcf}.xml");
        });
        return endpoints;
    }

    private static async Task<IResult> ReceiveAsync(HttpRequest request,
        DgiiIncomingFiscalReceptionService service, bool isCommercialApproval,
        CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
            return Results.BadRequest(new { error = "Envía el documento en el campo multipart/form-data xml." });

        try
        {
            var form = await request.ReadFormAsync(cancellationToken);
            var files = form.Files.GetFiles("xml");
            if (files.Count != 1 || files[0].Length is <= 0 or > MaximumXmlBytes)
                return Results.BadRequest(new { error = "Se requiere un único archivo xml de hasta 2 MB." });

            await using var stream = files[0].OpenReadStream();
            using var content = new MemoryStream((int)files[0].Length);
            await stream.CopyToAsync(content, cancellationToken);
            var signedXml = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(content.GetBuffer(), 0, checked((int)content.Length));

            var result = await service.ReceiveAsync(signedXml, isCommercialApproval, cancellationToken);
            return result.SignedAcknowledgementXml is { } acknowledgement
                ? Results.Text(acknowledgement, "application/xml", Encoding.UTF8, StatusCodes.Status200OK)
                : Results.StatusCode(StatusCodes.Status200OK);
        }
        catch (DecoderFallbackException)
        {
            return Results.BadRequest(new { error = "El archivo XML debe estar codificado en UTF-8." });
        }
        catch (DomainException exception)
        {
            return Results.BadRequest(new { error = exception.Message });
        }
    }
}
