using System.Security.Cryptography;
using System.Text;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Application.Tests;

[TestClass]
public sealed class PosOfflineCheckoutPayloadTests
{
    [TestMethod]
    public void SignedCheckoutRejectsChangesToPriceListAndFiscalDocument()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var request = new CheckoutRequest(null, PaymentMethod.Cash,
            [new CheckoutLine(Guid.NewGuid(), 1)], Guid.NewGuid(),
            PriceListId: Guid.NewGuid(), FiscalNcfType: "B02");
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] Payload(CheckoutRequest value) => Encoding.UTF8.GetBytes(
            PosOfflineCheckoutPayload.Create(tenantId, userId, deviceId, value));
        var signature = key.SignData(Payload(request), HashAlgorithmName.SHA256);

        Assert.IsTrue(key.VerifyData(Payload(request), signature, HashAlgorithmName.SHA256));
        Assert.IsFalse(key.VerifyData(Payload(request with { PriceListId = Guid.NewGuid() }), signature, HashAlgorithmName.SHA256));
        Assert.IsFalse(key.VerifyData(Payload(request with { PriceListId = null }), signature, HashAlgorithmName.SHA256));
        Assert.IsFalse(key.VerifyData(Payload(request with { FiscalNcfType = "B01" }), signature, HashAlgorithmName.SHA256));
        Assert.IsFalse(key.VerifyData(Payload(request with { FiscalNcfType = null }), signature, HashAlgorithmName.SHA256));
    }
}
