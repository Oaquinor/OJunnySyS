using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Accounting;

public enum ExpenseApprovalStatus { PendingApproval, Approved, Rejected, Paid, Cancelled }

/// <summary>A tenant-scoped request for an operating expense. Approval alone never posts money or accounting.</summary>
public sealed class ExpenseApprovalRequest : TenantEntity
{
    private readonly List<ExpenseApprovalAttachment> _attachments = [];
    private ExpenseApprovalRequest() { }

    public ExpenseApprovalRequest(Guid tenantId, string number, Guid requestedByUserId, DateOnly issuedOn,
        string description, Guid? supplierId, string? supplierName, string? supplierDocumentNumber,
        Guid? taxProfileId, decimal taxRate, decimal subtotal, Guid expenseAccountId, string expenseAccountCode,
        string expenseAccountName, Guid? costCenterId, string? costCenterCode, string? costCenterName,
        string? justification = null) : base(tenantId)
    {
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 64) throw new DomainException("El número de solicitud de gasto no es válido.");
        if (requestedByUserId == Guid.Empty) throw new DomainException("El solicitante del gasto es obligatorio.");
        if (issuedOn == default) throw new DomainException("La fecha del gasto es obligatoria.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length is < 3 or > 240) throw new DomainException("El concepto debe tener entre 3 y 240 caracteres.");
        if ((supplierId is null) != (supplierName is null) || supplierId == Guid.Empty) throw new DomainException("El proveedor de la solicitud no está completo.");
        if (supplierName?.Trim().Length > 160 || supplierDocumentNumber?.Trim().Length > 100 || (supplierId is null && !string.IsNullOrWhiteSpace(supplierDocumentNumber))) throw new DomainException("Los datos del proveedor no son válidos.");
        if (taxProfileId == Guid.Empty || taxRate is < 0m or > 1m) throw new DomainException("El perfil o porcentaje de impuesto no es válido.");
        if (subtotal is <= 0m or > 999999999999.99m || subtotal != decimal.Round(subtotal, 2, MidpointRounding.AwayFromZero)) throw new DomainException("El subtotal debe ser positivo y tener hasta dos decimales.");
        if (expenseAccountId == Guid.Empty || string.IsNullOrWhiteSpace(expenseAccountCode) || expenseAccountCode.Trim().Length > 20 || string.IsNullOrWhiteSpace(expenseAccountName) || expenseAccountName.Trim().Length > 120) throw new DomainException("La cuenta de gasto no es válida.");
        if ((costCenterId is null) != (costCenterCode is null) || (costCenterId is null) != (costCenterName is null) || costCenterId == Guid.Empty) throw new DomainException("El centro de costo de la solicitud no está completo.");
        if (costCenterCode?.Trim().Length is < 2 or > 24 || costCenterName?.Trim().Length is < 2 or > 120) throw new DomainException("El centro de costo no es válido.");
        if (justification?.Trim().Length > 1000) throw new DomainException("La justificación no puede superar 1,000 caracteres.");

        Number = number.Trim(); RequestedByUserId = requestedByUserId; IssuedOn = issuedOn; Description = description.Trim();
        SupplierId = supplierId; SupplierName = supplierName?.Trim(); SupplierDocumentNumber = string.IsNullOrWhiteSpace(supplierDocumentNumber) ? null : supplierDocumentNumber.Trim();
        TaxProfileId = taxProfileId; TaxRate = taxRate; Subtotal = subtotal;
        TaxAmount = decimal.Round(subtotal * taxRate, 2, MidpointRounding.AwayFromZero); Total = Subtotal + TaxAmount;
        if (Total > 999999999999.99m) throw new DomainException("El total de la solicitud supera el límite permitido.");
        ExpenseAccountId = expenseAccountId; ExpenseAccountCode = expenseAccountCode.Trim(); ExpenseAccountName = expenseAccountName.Trim();
        CostCenterId = costCenterId; CostCenterCode = costCenterCode?.Trim(); CostCenterName = costCenterName?.Trim();
        Justification = string.IsNullOrWhiteSpace(justification) ? null : justification.Trim();
        Status = ExpenseApprovalStatus.PendingApproval;
    }

    public string Number { get; private set; } = string.Empty;
    public Guid RequestedByUserId { get; private set; }
    public DateOnly IssuedOn { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public Guid? SupplierId { get; private set; }
    public string? SupplierName { get; private set; }
    public string? SupplierDocumentNumber { get; private set; }
    public Guid? TaxProfileId { get; private set; }
    public decimal TaxRate { get; private set; }
    public decimal Subtotal { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal Total { get; private set; }
    public Guid ExpenseAccountId { get; private set; }
    public string ExpenseAccountCode { get; private set; } = string.Empty;
    public string ExpenseAccountName { get; private set; } = string.Empty;
    public Guid? CostCenterId { get; private set; }
    public string? CostCenterCode { get; private set; }
    public string? CostCenterName { get; private set; }
    public string? Justification { get; private set; }
    public ExpenseApprovalStatus Status { get; private set; }
    public Guid? DecidedByUserId { get; private set; }
    public DateTimeOffset? DecidedAtUtc { get; private set; }
    public string? DecisionNote { get; private set; }
    public Guid? ExpenseId { get; private set; }
    public long Revision { get; private set; }
    public IReadOnlyCollection<ExpenseApprovalAttachment> Attachments => _attachments;

    public ExpenseApprovalAttachment AddAttachment(Guid uploadedByUserId, string fileName, string contentType, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (Status is ExpenseApprovalStatus.Rejected or ExpenseApprovalStatus.Cancelled)
            throw new DomainException("No se puede adjuntar un archivo a una solicitud rechazada o cancelada.");
        var file = PrivateAttachmentFile.Validate(fileName, contentType, content);
        var hash = file.Sha256;
        var existing = _attachments.SingleOrDefault(x => x.Sha256 == hash);
        if (existing is not null) return existing;
        if (_attachments.Count >= 5) throw new DomainException("Cada solicitud admite hasta cinco comprobantes adjuntos.");
        var attachment = new ExpenseApprovalAttachment(TenantId, Id, uploadedByUserId, fileName, contentType, content);
        _attachments.Add(attachment); MarkUpdated(); return attachment;
    }

    public void Approve(Guid actorId, string? note, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsurePendingAndRevision(expectedRevision);
        EnsureDifferentApprover(actorId);
        RecordDecision(actorId, note, nowUtc);
        Status = ExpenseApprovalStatus.Approved;
        AdvanceRevision();
    }

    public void Reject(Guid actorId, string reason, long expectedRevision, DateTimeOffset nowUtc)
    {
        EnsurePendingAndRevision(expectedRevision);
        EnsureDifferentApprover(actorId);
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("Indica el motivo del rechazo.");
        RecordDecision(actorId, reason, nowUtc);
        Status = ExpenseApprovalStatus.Rejected;
        AdvanceRevision();
    }

    public void MarkPaid(Guid expenseId)
    {
        if (Status != ExpenseApprovalStatus.Approved || expenseId == Guid.Empty || ExpenseId is not null)
            throw new DomainException("Solo una solicitud aprobada y no pagada puede vincularse a un gasto.");
        ExpenseId = expenseId; Status = ExpenseApprovalStatus.Paid; AdvanceRevision();
    }

    public void Cancel(Guid actorId, long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (actorId != RequestedByUserId || Status != ExpenseApprovalStatus.PendingApproval)
            throw new DomainException("Solo el solicitante puede cancelar una solicitud pendiente.");
        Status = ExpenseApprovalStatus.Cancelled; AdvanceRevision();
    }

    private void EnsurePendingAndRevision(long expectedRevision)
    {
        EnsureRevision(expectedRevision);
        if (Status != ExpenseApprovalStatus.PendingApproval) throw new DomainException("Solo se puede decidir una solicitud pendiente.");
    }
    private void EnsureDifferentApprover(Guid actorId)
    {
        if (actorId == Guid.Empty) throw new DomainException("El usuario que decide es obligatorio.");
        if (actorId == RequestedByUserId) throw new DomainException("Quien solicita el gasto no puede aprobarlo ni rechazarlo.");
    }
    private void RecordDecision(Guid actorId, string? note, DateTimeOffset nowUtc)
    {
        var value = note?.Trim();
        if (value?.Length > 500) throw new DomainException("La nota de decisión no puede superar 500 caracteres.");
        DecidedByUserId = actorId; DecidedAtUtc = nowUtc.ToUniversalTime(); DecisionNote = string.IsNullOrWhiteSpace(value) ? null : value;
    }
    private void EnsureRevision(long expected) { if (Revision != expected) throw new ConcurrencyConflictException("La solicitud cambió en otra sesión. Recarga antes de continuar."); }
    private void AdvanceRevision() { Revision = checked(Revision + 1); MarkUpdated(); }
}
