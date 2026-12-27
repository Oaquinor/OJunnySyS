using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Application.Contracts;

public sealed record ElectronicFiscalProfileDto(DgiiEnvironment Environment, string CertificateThumbprint,
    DateTimeOffset CertificateExpiresAtUtc, bool ProductionAuthorized, long Revision, bool IsConfigured);

public sealed record ConfigureElectronicFiscalProfileRequest(DgiiEnvironment Environment, byte[] PfxCertificate,
    string CertificatePassword, bool ProductionAuthorized, long ExpectedRevision);

public sealed record ElectronicFiscalSequenceDto(Guid Id, string DocumentType, long FirstNumber, long LastNumber,
    long NextNumber, DateOnly ValidThrough, bool IsActive, bool IsExhausted, long Remaining, long Revision);

public sealed record CreateElectronicFiscalSequenceRequest(string DocumentType, long FirstNumber, long LastNumber,
    DateOnly ValidThrough);

public sealed record PrepareElectronicFiscalSaleRequest(string IncomeType = "01", string DocumentType = "32");

public sealed record ElectronicFiscalDocumentDto(Guid Id, Guid SaleId, string DocumentType, string ENcf,
    DateTimeOffset IssuedAtUtc, bool IsConsumerSummary, ElectronicFiscalDocumentStatus Status, string Environment,
    string? TrackId, string? ResponseCode, string? ResponseMessage, bool? SequenceUsed,
    int SubmissionAttempts, DateTimeOffset? SubmittedAtUtc, Guid? SaleReturnId = null,
    ElectronicFiscalRepresentationDto? Representation = null);
public sealed record ElectronicFiscalRepresentationDto(string QrCodeDataUri, string QueryUrl, string SecurityCode,
    string SignatureDate, DateOnly IssueDate, string? ModifiedENcf, string DocumentTitle, string IssuerName,
    string IssuerRnc, string IssuerAddress, string IssuerMunicipality, string IssuerMunicipalityName,
    string IssuerProvince, string IssuerProvinceName,
    string? BuyerName, string? BuyerRnc, string? BuyerAddress,
    DateOnly? SequenceExpirationDate, decimal TaxableSubtotal, decimal ExemptSubtotal, decimal TotalTax,
    decimal Total, IReadOnlyList<ElectronicFiscalRepresentationLineDto> Lines, string? ModificationDescription);
public sealed record ElectronicFiscalRepresentationLineDto(int Number, string Description, string? Unit,
    decimal Quantity, decimal UnitPrice, decimal Discount, decimal Tax, decimal Value, bool IsExempt,
    int BillingIndicator);
public sealed record ElectronicFiscalRepresentationPageDto(int Number, int Count,
    IReadOnlyList<ElectronicFiscalRepresentationLineDto> Lines, decimal TaxableSubtotal,
    decimal ExemptSubtotal, decimal TotalTax, bool IsLastPage);

public sealed record DgiiConsumerInvoiceDraft(string IssuerRnc, string IssuerLegalName, string IssuerAddress,
    string? IssuerPhone, string? IssuerEmail, string? BuyerRnc, string? BuyerName, string? BuyerEmail,
    string? BuyerAddress, string ENcf, DateTimeOffset IssuedAt, DateTimeOffset SignatureAt, string IncomeType,
    string PaymentType, IReadOnlyList<DgiiInvoicePayment> Payments, IReadOnlyList<DgiiInvoiceLine> Lines,
    string DocumentType = "32", DateOnly? SequenceExpiresAt = null, DateOnly? PaymentDueDate = null,
    string? IssuerMunicipality = null, string? IssuerProvince = null);
public sealed record DgiiInvoicePayment(string Form, decimal Amount);
public sealed record DgiiInvoiceLine(string Sku, string Name, decimal Quantity, decimal UnitPrice, decimal DiscountAmount,
    decimal NetAmount, decimal TaxAmount, DgiiTaxIndicator? TaxIndicator, decimal TaxRate);
public sealed record DgiiConsumerInvoiceSummary(string Xml, string SecurityCode, string ENcf);
public sealed record PrepareElectronicFiscalReturnRequest(string Reason);
public sealed record DgiiElectronicCreditNoteDraft(string IssuerRnc, string IssuerLegalName, string IssuerAddress,
    string? IssuerPhone, string? IssuerEmail, string? BuyerRnc, string? BuyerName, string? BuyerEmail,
    string? BuyerAddress, string ENcf, DateTimeOffset IssuedAt, DateTimeOffset SignatureAt, string IncomeType,
    string PaymentType, string ModifiedENcf, DateTimeOffset ModifiedIssuedAt, int ModificationCode, string Reason,
    IReadOnlyList<DgiiInvoiceLine> Lines, string? IssuerMunicipality = null, string? IssuerProvince = null);

public sealed record DgiiElectronicFiscalAcknowledgementDraft(string IssuerRnc, string BuyerRnc, string ElectronicNcf,
    bool WasReceived, DateTimeOffset AcknowledgedAt, int? RejectionReasonCode = null);

public sealed record DgiiIncomingFiscalDocument(string DocumentType, string IssuerRnc, string BuyerRnc,
    string ElectronicNcf, int? CommercialState);
public sealed record DgiiIncomingTenant(Guid Id, OJunnySyS.Domain.Tenancy.Tenant Tenant,
    ElectronicFiscalProfile? FiscalProfile);
public sealed record DgiiIncomingFiscalReceptionResult(string? SignedAcknowledgementXml, bool IsDuplicate);
public sealed record DgiiStoredIncomingFiscalDocument(ReceivedElectronicFiscalDocument Document, bool IsDuplicate);
public sealed record ReceivedElectronicFiscalDocumentDto(Guid Id, string DocumentType, string IssuerRnc,
    string BuyerRnc, string ElectronicNcf, int? CommercialState, Guid? RelatedIssuedDocumentId,
    DateTimeOffset ReceivedAtUtc, string XmlSha256);

public sealed record ElectronicFiscalCertificationAttemptDto(Guid Id, string ScenarioName, string DocumentType,
    string XmlSha256, ElectronicFiscalCertificationStatus Status, string? TrackId, string? ResponseCode,
    string? ResponseMessage, int SubmissionAttempts, DateTimeOffset CreatedAtUtc, DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? LastCheckedAtUtc);

public sealed record ElectronicFiscalLocalValidationDto(string DocumentType, string XmlSha256,
    string CertificateThumbprint, DateTimeOffset CertificateExpiresAtUtc, int SignedXmlLength);

public sealed record ElectronicFiscalLocalSigningResult(string SignedXml, string CertificateThumbprint,
    DateTimeOffset CertificateExpiresAtUtc);
public sealed record ElectronicFiscalLocalCertificateCheckDto(string CertificateThumbprint,
    string CertificateSubject, string CertificateIssuer, DateTimeOffset CertificateNotBeforeUtc,
    DateTimeOffset CertificateExpiresAtUtc, int SignedXmlLength, bool XsdValid, bool SignatureValid);
