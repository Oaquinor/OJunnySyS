using OJunnySyS.Domain.Audit;

namespace OJunnySyS.Application.Contracts;

public sealed record AuditLogFilter(int Page = 1, int PageSize = 50, string? EntityType = null,
    AuditAction? Action = null, Guid? ActorUserId = null, DateTimeOffset? FromUtc = null, DateTimeOffset? ToUtc = null);

public sealed record AuditLogEntryDto(Guid Id, Guid? ActorUserId, string ActorName, AuditAction Action,
    string Module, string? Screen, string EntityType, Guid EntityId, DateTimeOffset OccurredAtUtc,
    string Result, string? EventCode, string? CorrelationId, IReadOnlyList<string> ChangedFields,
    IReadOnlyList<AuditFieldChangeDto> ChangedValues);

public sealed record AuditFieldChangeDto(string Field, string? Before, string? After, bool Redacted);

public sealed record AuditLogPageDto(IReadOnlyList<AuditLogEntryDto> Items, int Page, int PageSize, int TotalCount);

public enum ReportExportType { Sales, FinancialStatements, CashFlow, CostCenterSales, CustomerStatement, ProductProfitability, DesignerPreview, PayablesAging, ReceivablesAging, TrialBalance, PurchaseOrder, BankReconciliation }
public sealed record ReportExportRequest(ReportExportType Type, DateOnly From, DateOnly To,
    bool HasWarehouseFilter = false, bool HasSellerFilter = false, bool HasDocumentFilter = false, bool HasCustomerFilter = false);
public sealed record ReportReadRequest(ReportExportType Type, DateOnly From, DateOnly To,
    bool HasWarehouseFilter = false, bool HasSellerFilter = false, bool HasDocumentFilter = false, string? CorrelationId = null);

public enum PrivateAttachmentKind { SupplierInvoice, ExpenseApproval }
public sealed record PrivateAttachmentReadRequest(Guid AttachmentId, PrivateAttachmentKind Kind,
    string? CorrelationId = null, bool IsArchiveExport = false);
public sealed record CustomerStatementReadRequest(Guid CustomerId, DateOnly From, DateOnly To, string? CorrelationId = null);
public sealed record SaleReceiptReadRequest(Guid SaleId, string? CorrelationId = null);

public enum SensitiveReadKind { IncomingFiscalDocument, IncomingFiscalAcknowledgement, CustomerProfile, SubscriptionBillingPage }
public sealed record SensitiveReadRequest(Guid RecordId, SensitiveReadKind Kind, string? CorrelationId = null);
