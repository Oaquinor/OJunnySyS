using OJunnySyS.Domain.Sales;
using OJunnySyS.Domain.Purchasing;
using OJunnySyS.Domain.Cash;
using OJunnySyS.Domain.Crm;

namespace OJunnySyS.Application.Contracts;

public sealed record ProductDto(Guid Id, string Sku, string Name, string Category, decimal UnitPrice, decimal StockOnHand, string? Barcode, bool IsActive = true, long Revision = 0, decimal? TaxRateOverride = null, Guid? TaxProfileId = null, string? TaxProfileName = null, decimal? TaxProfileRate = null, string? ImageUrl = null, Guid? ProductCategoryId = null, string? VariantFamily = null, string? VariantLabel = null)
{
    public string DisplayName => string.IsNullOrWhiteSpace(VariantLabel) ? Name : $"{Name} · {VariantLabel}";
}
public sealed record ReplenishmentSuggestion(Guid ProductId, string Sku, string ProductName, decimal OnHand, int Quantity, decimal EstimatedCost, decimal Minimum);
public sealed record ProductCatalogSummaryDto(int ActiveProducts, int LowStockProducts, decimal AvailableUnits);
public static class ProductCatalogPolicy
{
    public const int LowStockThreshold = 5;
}
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
public sealed record UpdateProductRequest(string Sku, string Name, string Category, decimal UnitPrice, string? Barcode, long ExpectedRevision, decimal? TaxRateOverride = null, Guid? TaxProfileId = null, string? ImageUrl = null, Guid? ProductCategoryId = null, string? VariantFamily = null, string? VariantLabel = null);
public sealed record ProductCategoryDto(Guid Id, string Name, Guid? ParentCategoryId, string? ParentName, string DisplayPath, bool IsActive, long Revision);
public sealed record CreateProductCategoryRequest(string Name, Guid? ParentCategoryId = null);
public sealed record SetProductCategoryActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record TaxProfileDto(Guid Id, string Code, string Name, decimal Rate, bool IsActive, long Revision,
    OJunnySyS.Domain.Fiscal.DgiiTaxIndicator? DgiiTaxIndicator = null);
public sealed record CreateTaxProfileRequest(string Code, string Name, decimal Rate, OJunnySyS.Domain.Fiscal.DgiiTaxIndicator? DgiiTaxIndicator = null);
public sealed record UpdateTaxProfileRequest(string Name, decimal Rate, long ExpectedRevision,
    OJunnySyS.Domain.Fiscal.DgiiTaxIndicator? DgiiTaxIndicator = null);
public sealed record SetTaxProfileActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record SetProductActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record ProductImportRow(int SourceLine, string Sku, string Name, string Group, string? Subgroup,
    decimal UnitPrice, string? Barcode, decimal? TaxRateOverride, string? VariantFamily = null, string? VariantLabel = null);
public sealed record ProductImportIssue(int SourceLine, string Sku, string Name, string Message);
public sealed record ProductImportRowPreview(int SourceLine, string Sku, string Name, string Category, decimal UnitPrice,
    string Action, IReadOnlyList<string> Errors);
public sealed record ProductImportPreview(int TotalRows, int CreateCount, int UpdateCount,
    IReadOnlyList<ProductImportRowPreview> Rows, IReadOnlyList<ProductImportIssue> Issues)
{
    public bool CanImport => TotalRows > 0 && Issues.Count == 0;
}
public sealed record ProductImportResult(int Created, int Updated);
public sealed record CustomerDto(Guid Id, string Name, string Email, string Phone, string? Company, decimal LifetimeValue, long Revision, string FirstName, string LastName, DateTimeOffset CreatedAtUtc = default,
    string? TaxIdentifier = null, string? BillingAddress = null, string? City = null, string? Province = null, string? PostalCode = null, string? Notes = null);
public sealed record PosCustomerLookupDto(Guid Id, string Name, string? TaxIdentifier, bool IsActive);
public sealed record UpdateCustomerRequest(string FirstName, string LastName, string Email, string Phone, string? Company, long ExpectedRevision,
    string? TaxIdentifier = null, string? BillingAddress = null, string? City = null, string? Province = null, string? PostalCode = null, string? Notes = null);
public sealed record DeactivateCustomerRequest(long ExpectedRevision);
public sealed record CustomerContactDto(Guid Id, string Name, string? Role, string? Email, string? Phone, bool IsPrimary, bool IsActive, long Revision);
public sealed record SaveCustomerContactRequest(string Name, string? Role, string? Email, string? Phone, bool IsPrimary, long? ExpectedRevision = null);
public sealed record SalePaymentHistoryDto(string MethodName, decimal Amount, DateTimeOffset CreatedAtUtc);
public sealed record CustomerReceiptHistoryDto(string Number, string MethodName, decimal Amount, string? Reference, DateTimeOffset CreatedAtUtc);
public sealed record SaleReturnHistoryDto(string Number, decimal Total, decimal ReceivableCredit, decimal RefundAmount, DateTimeOffset CreatedAtUtc);
public sealed record SaleDto(Guid Id, string Number, string CustomerName, decimal Subtotal, decimal TaxAmount, decimal Total, PaymentMethod PaymentMethod, DateTimeOffset CreatedAtUtc, SaleStatus Status = SaleStatus.Completed, string? PaymentSummary = null, string? SellerName = null, DateOnly? DueDate = null, decimal AmountPaid = 0m, decimal BalanceDue = 0m,
    IReadOnlyList<SalePaymentHistoryDto>? PaymentHistory = null, IReadOnlyList<CustomerReceiptHistoryDto>? ReceiptHistory = null, IReadOnlyList<SaleReturnHistoryDto>? ReturnHistory = null, string? FiscalNcfType = null, string? FiscalNcf = null, SaleOrigin Origin = SaleOrigin.PointOfSale);
public sealed record SalesQuoteLineRequest(Guid ProductId, decimal Quantity, decimal? UnitPrice = null);
public sealed record CreateSalesQuoteRequest(Guid CustomerId, DateOnly ValidUntil, string? Notes, IReadOnlyCollection<SalesQuoteLineRequest> Lines);
public sealed record UpdateSalesQuoteRequest(Guid CustomerId, DateOnly ValidUntil, string? Notes, long ExpectedRevision, IReadOnlyCollection<SalesQuoteLineRequest> Lines);
public sealed record SalesQuoteStatusRequest(long ExpectedRevision);
public sealed record ConvertSalesQuoteRequest(long ExpectedRevision, string RegisterCode, DateOnly DueDate);
public sealed record SalesQuoteLineDto(Guid ProductId, string Sku, string ProductName, decimal Quantity, decimal UnitPrice, decimal LineTotal, decimal TaxRate, decimal TaxAmount);
public sealed record SalesQuoteDto(Guid Id, string Number, Guid CustomerId, string CustomerName, DateOnly ValidUntil, string? Notes, SalesQuoteStatus Status, decimal Subtotal, decimal TaxAmount, decimal Total, DateTimeOffset CreatedAtUtc, long Revision, Guid? ConvertedSaleId, IReadOnlyList<SalesQuoteLineDto> Lines);
public sealed record CheckoutLine(Guid ProductId, decimal Quantity, decimal DiscountPercent = 0m,
    decimal? ExpectedUnitPrice = null, decimal? ExpectedTaxRate = null);
public sealed record CheckoutPaymentLine(Guid PaymentMethodId, decimal Amount, string? Reference = null, decimal? CashReceived = null);
public sealed record CheckoutRequest(Guid? CustomerId, PaymentMethod PaymentMethod, IReadOnlyCollection<CheckoutLine> Lines, Guid IdempotencyKey = default, string RegisterCode = "MAIN", IReadOnlyCollection<CheckoutPaymentLine>? Payments = null, Guid? SellerUserId = null, DateOnly? DueDate = null, Guid? SalesQuoteId = null, long? SalesQuoteRevision = null, Guid? ParkedSaleId = null, Guid? OfflineDeviceId = null, Guid? PriceListId = null, string? FiscalNcfType = null, long? ExpectedPriceListRevision = null);
public sealed record CustomerReceiptRequest(Guid IdempotencyKey, decimal Amount, Guid PaymentMethodId, string? Reference = null, string RegisterCode = "MAIN");
public sealed record SaleReturnLineRequest(Guid SaleLineId, decimal Quantity, bool IsDamaged = false);
public sealed record CreateSaleReturnRequest(Guid IdempotencyKey, IReadOnlyCollection<SaleReturnLineRequest> Lines, Guid? RefundPaymentMethodId = null, string RegisterCode = "MAIN");
public sealed record ReceivableDto(Guid SaleId, string Number, Guid CustomerId, string CustomerName, DateOnly? DueDate, DateTimeOffset IssuedAtUtc, decimal Total, decimal AmountPaid, decimal BalanceDue, decimal AdvanceApplied = 0m, decimal ReturnedTotal = 0m);
public sealed record ReceivableAgingBucketDto(string Bucket, int Count, decimal Balance);
public sealed record ReceivablesAgingSummary(int OpenInvoices, decimal TotalBalance, IReadOnlyList<ReceivableAgingBucketDto> Bands);
public sealed record ReceivablesAgingPageData(ReceivablesAgingSummary Summary, IReadOnlyList<ReceivableDto> Items, int Page, int PageSize);
public sealed record ReceivablesAgingReport(DateOnly AsOfDate, int OpenInvoices, decimal TotalBalance, IReadOnlyList<ReceivableAgingBucketDto> Bands, IReadOnlyList<ReceivableDto> Items, int Page = 1, int PageSize = 50)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(OpenInvoices / (double)PageSize));
}
public enum CustomerStatementEntryType { Sale, Payment, CreditNote, Refund }
public sealed record StatementReceipt(string Number, string Method, Guid? EntryId, DateOnly? EntryDate);
public sealed record CustomerStatementMovement(Guid SaleId, DateTimeOffset OccurredAtUtc, string Reference, CustomerStatementEntryType Type, string Description, DateOnly? DueDate, decimal Debit, decimal Credit) { public StatementReceipt? Receipt { get; init; } }
public sealed record CustomerStatementData(decimal OpeningBalance, IReadOnlyList<CustomerStatementMovement> Movements);
public sealed record CustomerStatementLine(Guid SaleId, DateTimeOffset OccurredAtUtc, string Reference, CustomerStatementEntryType Type, string Description, DateOnly? DueDate, decimal Debit, decimal Credit, decimal Balance) { public StatementReceipt? Receipt { get; init; } }
public sealed record CustomerStatementReport(Guid CustomerId, string CustomerName, DateOnly From, DateOnly To, decimal OpeningBalance, decimal Invoiced, decimal Collected, decimal ClosingBalance, IReadOnlyList<CustomerStatementLine> Entries)
{
    public decimal TotalDebits => Entries.Sum(x => x.Debit);
    public decimal TotalCredits => Entries.Sum(x => x.Credit);
    public decimal Credited => Entries.Where(x => x.Type == CustomerStatementEntryType.CreditNote).Sum(x => x.Credit);
    public decimal Refunded => Entries.Where(x => x.Type == CustomerStatementEntryType.Refund).Sum(x => x.Debit);
}
public sealed record DashboardSummary(decimal SalesToday, int OrdersToday, int ActiveCustomers, int LowStockProducts, IReadOnlyList<SaleDto> RecentSales);
public sealed record DashboardWidgetPreferenceDto(string WidgetKey, string Label, int SortOrder, bool IsVisible);
public sealed record PaymentBreakdown(string Method, int Sales, decimal Total);
public sealed record ProductSalesSummary(string ProductName, decimal Quantity, decimal Revenue, decimal Cost, decimal GrossProfit, decimal UncostedUnits);
public sealed record ProductProfitabilityLine(Guid ProductId, string Sku, string ProductName, int Transactions, decimal UnitsSold, decimal UnitsReturned,
    decimal NetUnits, decimal NetRevenue, decimal KnownCostOfGoods, decimal GrossProfit, decimal? GrossMarginPercent, decimal UncostedUnits);
public sealed record ProductProfitabilityReportDto(DateOnly From, DateOnly To, int Products, decimal UnitsSold, decimal UnitsReturned,
    decimal NetRevenue, decimal KnownCostOfGoods, decimal GrossProfit, decimal UncostedUnits,
    IReadOnlyList<ProductProfitabilityLine> Items);
public sealed record InventoryValuationDto(decimal CostedInventoryValue, decimal UncostedUnits);
public sealed record SellerSalesSummary(string SellerName, int Sales, decimal Revenue);
public sealed record DailySalesSummary(DateOnly Date, decimal Total);
public sealed record CustomerSalesSummary(Guid? CustomerId, string CustomerName, int Sales, decimal Subtotal, decimal TaxAmount, decimal Total);
public sealed record WarehouseSalesSummary(Guid WarehouseId, int Sales, decimal Subtotal, decimal TaxAmount, decimal Total);
public sealed record SalesDocumentSummary(string Number, string? RelatedSaleNumber, string Type, DateTimeOffset Date, string CustomerName, string? SellerName, decimal Subtotal, decimal TaxAmount, decimal Total, decimal Collected, decimal Balance, string PaymentMethod, string Status, decimal AppliedAdvance = 0m);
public sealed record SupplierDto(Guid Id, string Name, string? TaxIdentifier, string Email, string Phone, string? Notes, long Revision, bool IsActive = true);
public sealed record SupplierCatalogSummaryDto(int ActiveSuppliers, int InactiveSuppliers);
public sealed record SetSupplierActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record PurchaseLineDto(Guid Id, Guid ProductId, string Sku, string ProductName, int Quantity, decimal ReceivedQuantity, decimal UnitCost, decimal LineTotal, decimal TaxRate = 0m, decimal TaxAmount = 0m);
public sealed record PurchaseOrderDto(Guid Id, string Number, string SupplierName, string? Reference, DateOnly? DueDate, PurchaseStatus Status, decimal Total, decimal AmountPaid, decimal BalanceDue, DateTimeOffset CreatedAtUtc, IReadOnlyList<PurchaseLineDto> Lines, IReadOnlyList<SupplierPaymentDto> Payments, Guid WarehouseId, decimal Subtotal = 0m, decimal TaxAmount = 0m, Guid? PurchaseRequestId = null);
public sealed record PurchaseOrderCatalogPage(IReadOnlyList<PurchaseOrderDto> Items, int TotalItems, int Page, int PageSize, int OpenOrders, decimal PendingUnits, decimal OutstandingBalance)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
}
public sealed record PurchaseOrderPageData(IReadOnlyList<PurchaseOrder> Items, int TotalItems, int Page, int PageSize, int OpenOrders, decimal PendingUnits, decimal OutstandingBalance);
public sealed record PurchaseRequestLineRequest(Guid ProductId, int Quantity, decimal EstimatedUnitCost = 0m);
public sealed record CreatePurchaseRequest(Guid WarehouseId, DateOnly NeededBy, string? Justification, IReadOnlyCollection<PurchaseRequestLineRequest> Lines);
public sealed record PurchaseRequestDecisionRequest(long ExpectedRevision, string? Note = null);
public sealed record ConvertPurchaseRequestRequest(Guid SupplierId, string? Reference, DateOnly? DueDate, long ExpectedRevision);
public sealed record PurchaseRequestDto(Guid Id, string Number, Guid RequestedByUserId, Guid WarehouseId, DateOnly NeededBy,
    string? Justification, PurchaseRequestStatus Status, Guid? DecidedByUserId, DateTimeOffset? DecidedAtUtc,
    string? DecisionNote, Guid? PurchaseOrderId, long Revision, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<PurchaseRequestLineDto> Lines);
public sealed record PurchaseRequestLineDto(Guid Id, Guid ProductId, string Sku, string ProductName, int Quantity, decimal EstimatedUnitCost);
public sealed record SupplierInvoiceLineRequest(Guid PurchaseOrderLineId, int Quantity);
public sealed record CreateSupplierInvoiceRequest(Guid PurchaseOrderId, string InvoiceNumber, DateOnly IssuedOn,
    DateOnly? DueDate, string? Reference, IReadOnlyCollection<SupplierInvoiceLineRequest> Lines,
    CreateSupplierInvoiceAttachmentRequest? Attachment = null);
public sealed record CreateSupplierInvoiceAttachmentRequest(string FileName, string ContentType, byte[] Content);
public sealed record SupplierInvoiceAttachmentDto(Guid Id, string FileName, string ContentType, int SizeBytes,
    string Sha256, Guid UploadedByUserId, DateTimeOffset UploadedAtUtc);
public sealed record SupplierInvoiceAttachmentFileDto(string FileName, string ContentType, byte[] Content);
public sealed record SupplierInvoiceDto(Guid Id, Guid PurchaseOrderId, string PurchaseOrderNumber, Guid SupplierId,
    string SupplierName, string InvoiceNumber, DateOnly IssuedOn, DateOnly? DueDate, string? Reference,
    decimal Subtotal, decimal TaxAmount, decimal Total, Guid MatchedByUserId, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<SupplierInvoiceLineDto> Lines, IReadOnlyList<SupplierInvoiceAttachmentDto>? Attachments = null);
public sealed record SupplierInvoiceLineDto(Guid Id, Guid PurchaseOrderLineId, Guid ProductId, string Sku,
    string ProductName, int Quantity, decimal UnitCost, decimal LineTotal, decimal TaxRate, decimal TaxAmount);
public sealed record PurchaseOrderInvoiceableLineDto(Guid PurchaseOrderLineId, Guid ProductId, string Sku, string ProductName,
    decimal ReceivedQuantity, int InvoicedQuantity, decimal AvailableToInvoice, decimal UnitCost, decimal TaxRate);
public sealed record SupplierInvoiceReturnableLineDto(Guid SupplierInvoiceLineId, Guid ProductId, string Sku, string ProductName,
    int InvoicedQuantity, int ReturnedQuantity, int AvailableToReturn, decimal WarehouseQuantity, decimal UnitCost, decimal TaxRate);
public sealed record CreateSupplierCreditNoteLineRequest(Guid SupplierInvoiceLineId, int Quantity);
public sealed record CreateSupplierCreditNoteRequest(Guid IdempotencyKey, Guid SupplierInvoiceId, string CreditNoteNumber,
    string? Reference, IReadOnlyCollection<CreateSupplierCreditNoteLineRequest> Lines);
public sealed record SupplierCreditNoteLineDto(Guid SupplierInvoiceLineId, Guid ProductId, string Sku, string ProductName,
    int Quantity, decimal UnitCost, decimal LineTotal, decimal TaxRate, decimal TaxAmount);
public sealed record SupplierCreditNoteDto(Guid Id, Guid SupplierInvoiceId, Guid PurchaseOrderId, string PurchaseOrderNumber,
    Guid SupplierId, string SupplierName, string InvoiceNumber, string CreditNoteNumber, DateOnly IssuedOn,
    string? Reference, decimal Subtotal, decimal TaxAmount, decimal Total, decimal AppliedToInvoiceAmount, decimal UnappliedAmount,
    Guid ActorUserId, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<SupplierCreditNoteLineDto> Lines);
public sealed record CreateSupplierCreditApplicationRequest(Guid IdempotencyKey, Guid SupplierCreditNoteId,
    Guid SupplierInvoiceId, decimal Amount);
public sealed record SupplierCreditApplicationDto(Guid Id, Guid SupplierCreditNoteId, Guid SupplierInvoiceId,
    Guid SupplierId, decimal Amount, DateOnly AppliedOn, Guid ActorUserId, DateTimeOffset CreatedAtUtc);
public sealed record SupplierCreditApplicationHistoryDto(Guid Id, string CreditNoteNumber, string SupplierName,
    string InvoiceNumber, decimal Amount, DateOnly AppliedOn, Guid ActorUserId, DateTimeOffset CreatedAtUtc);
public sealed record SupplierCreditBalanceDto(Guid SupplierCreditNoteId, string CreditNoteNumber, Guid SupplierId,
    string SupplierName, string OriginalInvoiceNumber, DateOnly IssuedOn, decimal OriginalAmount, decimal RemainingAmount);
public sealed record SupplierCreditInvoiceOptionDto(Guid SupplierInvoiceId, string InvoiceNumber, DateOnly? DueDate,
    decimal Total, decimal BalanceDue);
public sealed record CreateSupplierAdvanceRequest(Guid IdempotencyKey, Guid SupplierId, decimal Amount,
    SupplierPaymentMethod Method, string? Reference, string RegisterCode = "MAIN");
public sealed record CreateSupplierAdvanceApplicationRequest(Guid IdempotencyKey, Guid SupplierAdvanceId,
    Guid SupplierInvoiceId, decimal Amount);
public sealed record SupplierAdvanceBalanceDto(Guid Id, string Number, Guid SupplierId, string SupplierName,
    decimal Amount, decimal AppliedAmount, decimal RemainingAmount, SupplierPaymentMethod Method, string? Reference,
    DateOnly IssuedOn, Guid PaidByUserId, DateTimeOffset CreatedAtUtc);
public sealed record SupplierAdvanceApplicationHistoryDto(Guid Id, string AdvanceNumber, string SupplierName,
    string InvoiceNumber, decimal Amount, DateOnly AppliedOn, Guid ActorUserId, DateTimeOffset CreatedAtUtc);
public sealed record CreateCustomerAdvanceRequest(Guid IdempotencyKey, Guid CustomerId, decimal Amount,
    Guid PaymentMethodId, string? Reference = null, string RegisterCode = "MAIN");
public sealed record CreateCustomerAdvanceApplicationRequest(Guid IdempotencyKey, Guid CustomerAdvanceId, Guid SaleId, decimal Amount);
public sealed record CustomerAdvanceBalanceDto(Guid Id, string Number, Guid CustomerId, string CustomerName,
    decimal Amount, decimal AppliedAmount, decimal RemainingAmount, string MethodName, PaymentMethodType MethodType,
    string? Reference, DateOnly IssuedOn, Guid ReceivedByUserId, DateTimeOffset CreatedAtUtc);
public sealed record CustomerAdvanceInvoiceOptionDto(Guid SaleId, string Number, DateOnly? DueDate, decimal Total, decimal BalanceDue);
public sealed record CustomerAdvanceApplicationHistoryDto(Guid Id, string AdvanceNumber, string CustomerName,
    Guid SaleId, string SaleNumber, decimal Amount, DateOnly AppliedOn, Guid ActorUserId, DateTimeOffset CreatedAtUtc);
public sealed record GoodsReceivedNotInvoicedDto(Guid PurchaseOrderId, string PurchaseOrderNumber, string SupplierName, decimal Balance);
public sealed record CreateSupplierRequest(string Name, string? TaxIdentifier, string Email, string Phone, string? Notes);
public sealed record UpdateSupplierRequest(string Name, string? TaxIdentifier, string Email, string Phone, string? Notes, long ExpectedRevision);
public sealed record CreatePurchaseLineRequest(Guid ProductId, int Quantity, decimal UnitCost, decimal TaxRate = 0m);
public sealed record CreatePurchaseOrderRequest(Guid SupplierId, string? Reference, IReadOnlyCollection<CreatePurchaseLineRequest> Lines, DateOnly? DueDate = null, Guid WarehouseId = default);
public sealed record InventoryTransferRequest(Guid ProductId, Guid SourceWarehouseId, Guid DestinationWarehouseId, decimal Quantity, string? Reference = null, Guid IdempotencyKey = default);
public sealed record InventoryTransferResult(string Reference, decimal Quantity, Guid ProductId, Guid SourceWarehouseId, decimal SourceBalance, Guid DestinationWarehouseId, decimal DestinationBalance);
public sealed record InventoryAdjustmentRequest(Guid IdempotencyKey, Guid ProductId, Guid WarehouseId, decimal QuantityDelta, decimal? UnitCost, Guid CounterAccountId, string Reason, decimal? CountedQuantity = null);
public sealed record InventoryAdjustmentDto(Guid Id, string Number, DateTimeOffset CreatedAtUtc, Guid ProductId, string ProductSku, string ProductName,
    Guid WarehouseId, string WarehouseName, Guid ActorUserId, string ActorName, decimal QuantityDelta, decimal BalanceBefore, decimal BalanceAfter,
    decimal UnitCost, decimal ValuationAmount, string Reason, Guid CounterAccountId, string CounterAccountCode, string CounterAccountName, string? JournalEntryNumber, decimal? CountedQuantity = null);
public sealed record ReceivePurchaseLineRequest(Guid LineId, decimal Quantity);
public sealed record ReceivePurchaseOrderRequest(Guid IdempotencyKey, IReadOnlyCollection<ReceivePurchaseLineRequest> Lines);
public sealed record SupplierPaymentDto(Guid Id, Guid IdempotencyKey, decimal Amount, SupplierPaymentMethod Method, string? Reference, Guid PaidByUserId, DateTimeOffset CreatedAtUtc);
public sealed record CreateSupplierPaymentRequest(Guid IdempotencyKey, decimal Amount, SupplierPaymentMethod Method, string? Reference,
    string RegisterCode = "MAIN", Guid? SupplierInvoiceId = null);
public sealed record DeactivateSupplierRequest(long ExpectedRevision);
public enum PayableAgingBucket { NoDueDate, Current, Days1To30, Days31To60, Days61To90, Over90Days }
public sealed record PayableBalanceDto(Guid PurchaseOrderId, string Number, string SupplierName, string? Reference, DateOnly? DueDate,
    decimal Total, decimal AmountPaid, decimal BalanceDue, Guid? SupplierInvoiceId = null, string? InvoiceNumber = null, decimal CreditAmount = 0m);
public sealed record PayableAgingLineDto(Guid PurchaseOrderId, string Number, string SupplierName, string? Reference, DateOnly? DueDate,
    decimal Total, decimal AmountPaid, decimal BalanceDue, int DaysPastDue, PayableAgingBucket Bucket,
    Guid? SupplierInvoiceId = null, string? InvoiceNumber = null, decimal CreditAmount = 0m);
public sealed record PayableAgingBand(PayableAgingBucket Bucket, int Count, decimal Balance);
public sealed record PayablesAgingSummary(int OpenItems, decimal TotalBalance, IReadOnlyList<PayableAgingBand> Bands,
    int GoodsReceivedNotInvoicedItems = 0, decimal GoodsReceivedNotInvoicedBalance = 0m);
public sealed record PayablesAgingPageData(PayablesAgingSummary Summary, IReadOnlyList<PayableBalanceDto> Items, int Page, int PageSize);
public sealed record PayablesAgingReport(DateOnly AsOfDate, int OpenItems, decimal TotalBalance, IReadOnlyList<PayableAgingBand> Bands,
    IReadOnlyList<PayableAgingLineDto> Items, int Page = 1, int PageSize = 50,
    int GoodsReceivedNotInvoicedItems = 0, decimal GoodsReceivedNotInvoicedBalance = 0m)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(OpenItems / (double)PageSize));
}
public sealed record CashSessionDto(Guid Id, string RegisterCode, CashSessionStatus Status, decimal OpeningFloat, Guid OpenedByUserId, DateTimeOffset OpenedAtUtc, decimal CashSales, decimal CashIn, decimal CashOut, decimal ExpectedCash, DateTimeOffset? ClosedAtUtc, decimal? CountedCash, decimal? Difference, IReadOnlyList<CashMovementDto> Movements);
public sealed record CashMovementDto(Guid Id, string Number, CashMovementKind Kind, decimal Amount, string Description, Guid UserId, DateTimeOffset CreatedAtUtc);
public sealed record OpenCashSessionRequest(string RegisterCode, decimal OpeningFloat);
public sealed record CashMovementRequest(CashMovementKind Kind, decimal Amount, string Description,
    Guid CashPaymentMethodId, Guid CounterAccountId, Guid IdempotencyKey);
public sealed record CloseCashSessionRequest(decimal CountedCash, Guid? CashPaymentMethodId = null, Guid? DifferenceAccountId = null);
public sealed record SalePaymentDto(string MethodName, PaymentMethodType Type, decimal Amount, string? Reference, string? BankAccountName = null, decimal? CashReceived = null)
{
    public decimal? ChangeGiven => CashReceived - Amount;
}
public sealed record SaleReturnDto(Guid Id, string Number, decimal Subtotal, decimal TaxAmount, decimal Total, decimal ReceivableCredit, decimal RefundAmount, DateTimeOffset CreatedAtUtc, IReadOnlyList<SaleReturnLineDto> Lines, string? FiscalNcf = null, string? ModifiedFiscalNcf = null);
public sealed record SaleReturnLineDto(Guid SaleLineId, string Sku, string ProductName, decimal Quantity, decimal UnitPrice, decimal TaxRate, decimal LineTotal, decimal TaxAmount, decimal DiscountPercent = 0m, decimal DiscountAmount = 0m, bool IsDamaged = false);
public sealed record ReceiptBranchPrintDetailsDto(string? LegalName, string? TaxIdentifier, string? BusinessPhone, string? BusinessAddress, string? Header, string? Footer, PosReceiptLayoutDto? Layout = null);
public sealed record SaleReceiptDto(Guid Id, string Number, string CustomerName, decimal Subtotal, decimal TaxRate, decimal TaxAmount, decimal Total, PaymentMethod PaymentMethod, SaleStatus Status, DateTimeOffset CreatedAtUtc, string? RegisterCode, IReadOnlyList<ReceiptLineDto> Lines, IReadOnlyList<SalePaymentDto>? Payments = null, string? SellerName = null, IReadOnlyList<SaleReturnDto>? Returns = null, decimal BalanceDue = 0m, decimal DiscountAmount = 0m, string? PriceListName = null, ReceiptBranchPrintDetailsDto? BranchPrintDetails = null, string? FiscalNcfType = null, string? FiscalNcf = null, SaleOrigin Origin = SaleOrigin.PointOfSale, DateOnly? DueDate = null, IReadOnlyList<CustomerReceiptHistoryDto>? Collections = null);
public sealed record ReceiptLineDto(Guid SaleLineId, string Sku, string ProductName, decimal Quantity, decimal UnitPrice, decimal LineTotal, decimal TaxRate = 0m, decimal TaxAmount = 0m, decimal DiscountPercent = 0m, decimal DiscountAmount = 0m, decimal? CatalogUnitPrice = null, string? ManualPriceReason = null, string? ManualPriceCurrency = null);
public sealed record SalesReport(DateOnly From, DateOnly To, int SalesCount, decimal Subtotal, decimal TaxAmount, decimal Total,
    IReadOnlyList<PaymentBreakdown> Payments, IReadOnlyList<ProductSalesSummary> TopProducts, IReadOnlyList<DailySalesSummary> DailySales,
    IReadOnlyList<SellerSalesSummary>? Sellers = null, IReadOnlyList<CustomerSalesSummary>? Customers = null,
    IReadOnlyList<WarehouseSalesSummary>? Warehouses = null, IReadOnlyList<SalesDocumentSummary>? Documents = null);
public sealed record CashSessionReport(DateOnly From, DateOnly To, int Sessions, int OpenSessions, decimal CashSales, decimal CashIn,
    decimal CashOut, decimal CountedDifference, IReadOnlyList<CashSessionDto> Items);
public sealed record OpportunityDto(Guid Id, Guid CustomerId, string CustomerName, string Title, decimal ExpectedValue, DateOnly? ExpectedCloseDate, string? Description, OpportunityStage Stage, DateTimeOffset CreatedAtUtc, Guid? AssignedToUserId = null, string? AssignedToName = null);
public sealed record CreateOpportunityRequest(Guid CustomerId, string Title, decimal ExpectedValue, DateOnly? ExpectedCloseDate, string? Description, Guid? AssignedToUserId = null);
public sealed record UpdateOpportunityRequest(string Title, decimal ExpectedValue, DateOnly? ExpectedCloseDate, string? Description, Guid? AssignedToUserId = null);
public sealed record MoveOpportunityRequest(OpportunityStage Stage);
public sealed record CrmActivityDto(Guid Id, Guid CustomerId, string CustomerName, Guid? OpportunityId, Guid CreatedByUserId, CrmActivityKind Kind, string Subject, string? Details, DateTimeOffset OccurredAtUtc, DateTimeOffset? DueAtUtc, DateTimeOffset? CompletedAtUtc, Guid? AssignedToUserId = null, string? AssignedToName = null)
{
    public string EditVersion => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
        System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { Subject, Details, DueAtUtc, AssignedToUserId, CompletedAtUtc })));
    public bool IsCompleted => CompletedAtUtc is not null;
}
public sealed record CreateCrmActivityRequest(Guid CustomerId, Guid? OpportunityId, CrmActivityKind Kind, string Subject, string? Details, DateTimeOffset? DueAtUtc, Guid? AssignedToUserId = null);

public sealed record UpdateCrmTaskRequest(string Subject, string? Details, DateTimeOffset? DueAtUtc, Guid? AssignedToUserId, string ExpectedVersion);

public sealed record InventoryKardexMovement(Guid Id, DateTimeOffset OccurredAtUtc, InventoryMovementType Type,
    decimal QuantityDelta, decimal BalanceAfter, string Reference, decimal? UnitCostSnapshot = null, decimal? CostedQuantitySnapshot = null,
    decimal? ValuationAmountSnapshot = null, Guid? SourceDocumentId = null);
public sealed record InventoryKardexPageData(Guid ProductId, string ProductSku, string ProductName, Guid WarehouseId,
    string WarehouseName, DateOnly From, DateOnly To, decimal OpeningBalance, decimal ClosingBalance,
    IReadOnlyList<InventoryKardexMovement> Entries, int Page, int PageSize, int TotalEntries,
    int EvidencedEntries = 0, decimal AbsoluteQuantity = 0, decimal CostedQuantity = 0, decimal KnownIncomingAmount = 0, decimal KnownOutgoingAmount = 0);
public enum SupplierStatementEntryType { Invoice, Payment, CreditNote, CreditApplication, AdvanceApplication }
public sealed record SupplierStatementMovement(Guid Id, DateTimeOffset OccurredAtUtc, string Reference,
    SupplierStatementEntryType Type, string Description, decimal Debit, decimal Credit);
public sealed record SupplierStatementData(string SupplierName, decimal OpeningBalance,
    IReadOnlyList<SupplierStatementMovement> Movements);
public sealed record SupplierStatementLine(Guid Id, DateTimeOffset OccurredAtUtc, string Reference,
    SupplierStatementEntryType Type, string Description, decimal Debit, decimal Credit, decimal Balance);
public sealed record SupplierStatementReport(Guid SupplierId, string SupplierName, DateOnly From, DateOnly To,
    decimal OpeningBalance, decimal Invoiced, decimal Paid, decimal Credited, decimal ClosingBalance,
    IReadOnlyList<SupplierStatementLine> Entries);
