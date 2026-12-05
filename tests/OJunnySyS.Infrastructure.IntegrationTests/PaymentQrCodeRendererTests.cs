using OJunnySyS.Infrastructure.Fiscal;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class PaymentQrCodeRendererTests
{
    [TestMethod]
    public void Rendered_payment_payload_is_a_standalone_svg_qr()
    {
        var svg = new PaymentQrCodeRenderer().RenderSvg("bankapp://pay?account=123456&amount=1250.00");

        StringAssert.Contains(svg, "<svg");
        StringAssert.Contains(svg, "<path");
        Assert.IsFalse(svg.Contains("bankapp://pay", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Rejects_empty_or_oversized_payloads()
    {
        var renderer = new PaymentQrCodeRenderer();

        Assert.ThrowsExactly<ArgumentException>(() => renderer.RenderSvg(" "));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.RenderSvg(new string('x', 2001)));
    }
}
