using System.Globalization;
using OJunnySyS.Web.Components.Pages;

namespace OJunnySyS.Web.Presentation;

public sealed record ReportPaperSettings(decimal WidthMm, decimal HeightMm, decimal MarginMm, bool Continuous)
{
    public string WidthCss => WidthMm.ToString(CultureInfo.InvariantCulture) + "mm";
    public string HeightCss => HeightMm.ToString(CultureInfo.InvariantCulture) + "mm";
    public string MarginCss => MarginMm.ToString(CultureInfo.InvariantCulture) + "mm";

    public static ReportPaperSettings From(ReportDesignDocument? document)
    {
        var (width, height, continuous) = document?.Paper switch
        {
            "Carta" => (215.9m, 279.4m, false),
            "Legal" => (215.9m, 355.6m, false),
            "Térmico 58 mm" => (58m, 0m, true),
            "Térmico 80 mm" => (80m, 0m, true),
            _ => (210m, 297m, false)
        };
        if (!continuous && document?.Orientation == "Horizontal") (width, height) = (height, width);
        var margin = document?.Margin switch { "Compacto" => continuous ? 2m : 6m, "Amplio" => continuous ? 5m : 20m, _ => continuous ? 3m : 14m };
        return new(width, height, margin, continuous);
    }
}
