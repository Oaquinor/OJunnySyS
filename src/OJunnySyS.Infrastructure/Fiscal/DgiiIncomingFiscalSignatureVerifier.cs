using System.Security.Cryptography.Xml;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Extensions.Options;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Fiscal;

public sealed class DgiiIncomingSignatureOptions
{
    public string[] TrustedRootCertificatesPem { get; set; } = [];
    public bool CheckRevocationOnline { get; set; } = true;
}

/// <summary>Validates XMLDSIG integrity, certificate identity and its configured DGII trust chain.</summary>
public sealed partial class DgiiIncomingFiscalSignatureVerifier : IDgiiIncomingFiscalSignatureVerifier, IDisposable
{
    private readonly X509Certificate2Collection _trustedRoots = [];
    private readonly DgiiIncomingSignatureOptions _options;

    public DgiiIncomingFiscalSignatureVerifier(IOptions<DgiiIncomingSignatureOptions> options)
    {
        _options = options.Value;
        foreach (var pem in _options.TrustedRootCertificatesPem.Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            var root = X509Certificate2.CreateFromPem(pem);
            if (root.HasPrivateKey || !root.Extensions.OfType<X509BasicConstraintsExtension>().Any(extension => extension.CertificateAuthority))
            {
                root.Dispose();
                throw new InvalidOperationException("Cada certificado raíz DGII configurado debe ser público y tener BasicConstraints de autoridad certificadora.");
            }
            _trustedRoots.Add(root);
        }
    }

    public void Verify(string signedXml, string expectedSignerRnc)
    {
        if (_trustedRoots.Count == 0)
            throw new DomainException("La recepción e-CF no está habilitada: configura el certificado raíz de confianza de la DGII.");
        if (!RncPattern().IsMatch(expectedSignerRnc))
            throw new DomainException("El RNC esperado para validar la firma no es válido.");

        var document = LoadSafeXml(signedXml);
        var signatureNode = document.DocumentElement?.ChildNodes.OfType<XmlElement>()
            .SingleOrDefault(element => element.LocalName == "Signature" && element.NamespaceURI == SignedXml.XmlDsigNamespaceUrl)
            ?? throw new DomainException("No se encontró una firma XML única en la raíz del documento recibido.");
        var signature = new SignedXml(document);
        signature.LoadXml(signatureNode);
        if (signature.SignedInfo?.SignatureMethod != SignedXml.XmlDsigRSASHA256Url ||
            signature.SignedInfo.References.Count != 1 ||
            signature.SignedInfo.References.Cast<Reference>().Any(reference =>
                reference.Uri != string.Empty || reference.DigestMethod != SignedXml.XmlDsigSHA256Url))
            throw new DomainException("La firma del documento recibido no cumple el estándar XMLDSIG SHA-256 de DGII.");

        var embeddedCertificates = signature.KeyInfo?.OfType<KeyInfoX509Data>()
            .SelectMany(data => data.Certificates?.OfType<X509Certificate>() ?? [])
            .Select(certificate => new X509Certificate2(certificate))
            .ToArray() ?? [];
        if (embeddedCertificates.Length == 0)
            throw new DomainException("La firma del documento no incluye la cadena de certificados del emisor.");

        try
        {
            var signer = embeddedCertificates[0];
            if (!HasExpectedRnc(signer, expectedSignerRnc))
                throw new DomainException("El RNC del certificado firmante no coincide con el emisor del XML.");
            if (!signature.CheckSignature(signer, verifySignatureOnly: true))
                throw new DomainException("La firma digital del documento recibido no es válida.");

            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.AddRange(_trustedRoots);
            chain.ChainPolicy.ExtraStore.AddRange(embeddedCertificates.Skip(1).ToArray());
            chain.ChainPolicy.RevocationMode = _options.CheckRevocationOnline ? X509RevocationMode.Online : X509RevocationMode.NoCheck;
            chain.ChainPolicy.RevocationFlag = X509RevocationFlag.EntireChain;
            chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(5);
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
            if (!chain.Build(signer))
            {
                var reason = string.Join("; ", chain.ChainStatus.Select(status => status.StatusInformation.Trim()).Where(value => value.Length > 0));
                throw new DomainException(string.IsNullOrWhiteSpace(reason)
                    ? "La cadena del certificado firmante no llega a un certificado raíz DGII de confianza."
                    : $"La cadena del certificado firmante no es confiable: {reason}");
            }
        }
        finally
        {
            foreach (var certificate in embeddedCertificates) certificate.Dispose();
        }
    }

    private static bool HasExpectedRnc(X509Certificate2 certificate, string expectedRnc)
    {
        var subject = certificate.SubjectName.Decode(X500DistinguishedNameFlags.UseCommas);
        return SubjectSerialNumberPattern().Matches(subject).Any(match =>
            string.Equals(match.Groups[1].Value, expectedRnc, StringComparison.Ordinal));
    }

    private static XmlDocument LoadSafeXml(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml) || xml.Length > 2_000_000)
            throw new DomainException("El XML fiscal firmado está vacío o supera el máximo de 2 MB.");
        var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
        using var input = new StringReader(xml);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 2_000_000,
            MaxCharactersFromEntities = 0
        });
        document.Load(reader);
        return document;
    }

    [GeneratedRegex("^(?:\\d{9}|\\d{11})$", RegexOptions.CultureInvariant)]
    private static partial Regex RncPattern();

    [GeneratedRegex("(?:SERIALNUMBER|SN|2\\.5\\.4\\.5)\\s*=\\s*\"?([0-9]{9,11})\"?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SubjectSerialNumberPattern();

    public void Dispose()
    {
        foreach (var certificate in _trustedRoots) certificate.Dispose();
        _trustedRoots.Clear();
    }
}
