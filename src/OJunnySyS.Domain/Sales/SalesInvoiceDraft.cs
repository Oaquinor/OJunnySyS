using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Sales;

public enum SalesInvoiceDraftStatus { Draft, Issued, Cancelled }

/// <summary>Administrative preparation only; changing a draft never records a sale or moves stock.</summary>
public sealed class SalesInvoiceDraft : TenantEntity
{
    private SalesInvoiceDraft() { }
    public SalesInvoiceDraft(Guid tenantId, Guid createdByUserId, string title, string documentJson) : base(tenantId)
    {
        if (createdByUserId == Guid.Empty) throw new DomainException("El borrador requiere un autor.");
        CreatedByUserId = createdByUserId;
        SetContent(title, documentJson);
    }
    public Guid CreatedByUserId { get; private set; }
    public string Title { get; private set; } = "";
    public string DocumentJson { get; private set; } = "";
    public long Revision { get; private set; }
    public SalesInvoiceDraftStatus Status { get; private set; }
    public Guid? IssuedSaleId { get; private set; }

    public void Update(string title, string documentJson, long expectedRevision)
    {
        EnsureEditable(expectedRevision); SetContent(title, documentJson); AdvanceRevision();
    }
    public void Cancel(long expectedRevision)
    {
        EnsureEditable(expectedRevision); Status = SalesInvoiceDraftStatus.Cancelled; AdvanceRevision();
    }
    public void MarkIssued(Guid saleId, long expectedRevision)
    {
        EnsureEditable(expectedRevision);
        if (saleId == Guid.Empty) throw new DomainException("La factura emitida no es válida.");
        IssuedSaleId = saleId; Status = SalesInvoiceDraftStatus.Issued; AdvanceRevision();
    }
    private void SetContent(string title, string documentJson)
    {
        var normalized = title?.Trim() ?? "";
        if (normalized.Length is < 1 or > 160) throw new DomainException("El título debe tener entre 1 y 160 caracteres.");
        if (string.IsNullOrWhiteSpace(documentJson) || documentJson.Length > 100000)
            throw new DomainException("El contenido del borrador no es válido.");
        Title = normalized; DocumentJson = documentJson;
    }
    private void EnsureEditable(long expectedRevision)
    {
        if (Revision != expectedRevision) throw new ConcurrencyConflictException("El borrador cambió. Recarga antes de continuar.");
        if (Status != SalesInvoiceDraftStatus.Draft) throw new DomainException("Solo se puede modificar un borrador pendiente.");
    }
    private void AdvanceRevision() { Revision = checked(Revision + 1); MarkUpdated(); }
}
