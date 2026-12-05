using OJunnySyS.Application.Abstractions;
using QRCoder;

namespace OJunnySyS.Infrastructure.Fiscal;

public sealed class PaymentQrCodeRenderer : IPaymentQrCodeRenderer
{
    public string RenderSvg(string payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);
        if (payload.Length > 2000) throw new ArgumentOutOfRangeException(nameof(payload));

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        return new SvgQRCode(data).GetGraphic(5);
    }
}
