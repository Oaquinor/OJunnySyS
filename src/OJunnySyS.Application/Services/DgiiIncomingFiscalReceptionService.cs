using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public sealed partial class DgiiIncomingFiscalReceptionService(
    IDgiiIncomingFiscalDocumentParser parser,
    IDgiiIncomingFiscalDocumentRepository repository,
    IDgiiElectronicFiscalAcknowledgementBuilder acknowledgementBuilder,
    IDgiiElectronicInvoicingGateway dgiiGateway,
    ISecretProtector secretProtector)
{
    public async Task<DgiiIncomingFiscalReceptionResult> ReceiveAsync(string signedXml,
        bool isCommercialApproval, CancellationToken cancellationToken = default)
    {
        var document = parser.Parse(signedXml);
        if (isCommercialApproval != (document.DocumentType == "ACECF"))
            throw new DomainException("El documento recibido no corresponde al servicio DGII solicitado.");

        var receivingRnc = isCommercialApproval ? document.IssuerRnc : document.BuyerRnc;
        var company = await repository.FindTenantAsync(receivingRnc, cancellationToken)
            ?? throw new DomainException("No existe una empresa OJunnySyS activa con el RNC receptor indicado en el XML.");

        Guid? relatedIssuedDocumentId = null;
        string? signedAcknowledgement = null;
        if (isCommercialApproval)
        {
            relatedIssuedDocumentId = await repository.FindIssuedDocumentIdAsync(company.Id,
                document.ElectronicNcf[1..3], document.ElectronicNcf, receivingRnc, document.BuyerRnc,
                cancellationToken)
                ?? throw new DomainException("La aprobación comercial no corresponde a un e-CF emitido por esta empresa para ese comprador.");
        }
        else
        {
            var profile = company.FiscalProfile
                ?? throw new DomainException("Configura el certificado e-CF de esta empresa antes de recibir documentos fiscales.");
            if (profile.CertificateExpiresAtUtc <= DateTimeOffset.UtcNow)
                throw new DomainException("El certificado e-CF de la empresa receptora está vencido.");

            var pfx = Convert.FromBase64String(secretProtector.Unprotect(company.Id, profile.EncryptedCertificate));
            var password = secretProtector.Unprotect(company.Id, profile.EncryptedCertificatePassword);
            using var certificate = X509CertificateLoader.LoadPkcs12(pfx, password, X509KeyStorageFlags.EphemeralKeySet);
            if (!certificate.HasPrivateKey || certificate.Thumbprint != profile.CertificateThumbprint ||
                !CertificateMatchesRnc(certificate, receivingRnc))
                throw new DomainException("El certificado configurado no corresponde al RNC de la empresa receptora o no permite firmar.");

            var acknowledgement = acknowledgementBuilder.Build(new DgiiElectronicFiscalAcknowledgementDraft(
                document.IssuerRnc, document.BuyerRnc, document.ElectronicNcf, true,
                DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-4))));
            signedAcknowledgement = dgiiGateway.SignXml("ARECF", acknowledgement, certificate);
        }

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(signedXml)));
        var stored = await repository.SaveAsync(company.Id, document, relatedIssuedDocumentId, hash, signedXml,
            signedAcknowledgement, cancellationToken);
        return new(stored.Document.SignedAcknowledgementXml, stored.IsDuplicate);
    }

    private static bool CertificateMatchesRnc(X509Certificate2 certificate, string rnc)
    {
        var subject = certificate.SubjectName.Decode(X500DistinguishedNameFlags.UseCommas);
        return SubjectSerialNumberPattern().Matches(subject).Any(match =>
            string.Equals(match.Groups[1].Value, rnc, StringComparison.Ordinal));
    }

    [GeneratedRegex("(?:SERIALNUMBER|SN|2\\.5\\.4\\.5)\\s*=\\s*\"?([0-9]{9,11})\"?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SubjectSerialNumberPattern();
}
