namespace OJunnySyS.Application.Abstractions;

public interface IPaymentQrCodeRenderer
{
    string RenderSvg(string payload);
}
