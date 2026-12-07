namespace OJunnySyS.Application.Abstractions;

public interface IQrCodeRenderer
{
    string RenderSvg(string payload);
}
