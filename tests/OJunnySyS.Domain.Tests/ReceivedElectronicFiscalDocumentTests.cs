using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ReceivedElectronicFiscalDocumentTests
{
    private const string IssuerRnc = "101010101";
    private const string BuyerRnc = "131123456";
    private const string EcfXml = "<ECF />";
    private const string Hash = "A100000000000000000000000000000000000000000000000000000000000000";

    [TestMethod]
    public void Stores_verified_incoming_eCF_and_optional_signed_acknowledgement()
    {
        var receivedAt = DateTimeOffset.UtcNow;
        var received = new ReceivedElectronicFiscalDocument(Guid.NewGuid(), "31", IssuerRnc, BuyerRnc,
            "E310000000001", null, Hash, EcfXml, "<ARECF />", receivedAt);

        Assert.AreEqual("31", received.DocumentType);
        Assert.AreEqual("E310000000001", received.ElectronicNcf);
        Assert.AreEqual("<ARECF />", received.SignedAcknowledgementXml);
        Assert.AreEqual(receivedAt, received.ReceivedAtUtc);
    }

    [TestMethod]
    public void Stores_commercial_approval_state_only_for_ACECF()
    {
        var received = new ReceivedElectronicFiscalDocument(Guid.NewGuid(), "ACECF", IssuerRnc, BuyerRnc,
            "E310000000001", 2, Hash, "<ACECF />", null, DateTimeOffset.UtcNow,
            relatedIssuedDocumentId: Guid.NewGuid());

        Assert.AreEqual(2, received.CommercialState);
        Assert.Throws<DomainException>(() => new ReceivedElectronicFiscalDocument(Guid.NewGuid(), "ACECF",
            IssuerRnc, BuyerRnc, "E310000000001", null, Hash, "<ACECF />", null, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => new ReceivedElectronicFiscalDocument(Guid.NewGuid(), "ACECF",
            IssuerRnc, BuyerRnc, "E310000000001", 1, Hash, "<ACECF />", null, DateTimeOffset.UtcNow));
        Assert.Throws<DomainException>(() => new ReceivedElectronicFiscalDocument(Guid.NewGuid(), "31",
            IssuerRnc, BuyerRnc, "E310000000001", 2, Hash, EcfXml, "<ARECF />", DateTimeOffset.UtcNow));
    }
}
