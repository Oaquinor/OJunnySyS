namespace OJunnySyS.Web.Components.Pages;

/// <summary>Shared serialized layout contract used by the report editor and printable documents.</summary>
public sealed class ReportDesignDocument
{
    public string Paper { get; set; } = "A4";
    public int CustomWidthMm { get; set; } = 100;
    public int CustomHeightMm { get; set; } = 150;
    public string Orientation { get; set; } = "Vertical";
    public string Accent { get; set; } = "#176c4a";
    public string Margin { get; set; } = "Normal";
    public bool IsFavorite { get; set; }
    public bool UseForPosReceipt { get; set; }
    public int NextId { get; set; } = 2;
    public List<ReportDesignElement> Elements { get; set; } = [];

    public static ReportDesignDocument CreateDefault() => new()
    {
        Elements = [new ReportDesignElement { Id = 1, Type = "text", Text = "Gracias por su compra.", WidthPercent = 100, FontSize = 12, Color = "#64748b" }]
    };
}

public sealed class ReportDesignElement
{
    public int Id { get; set; }
    public string Type { get; set; } = "text";
    public string Text { get; set; } = string.Empty;
    public int WidthPercent { get; set; } = 100;
    public int FontSize { get; set; } = 14;
    public string Color { get; set; } = "#334155";
    public bool Locked { get; set; }
    public int GridColumn { get; set; } = 1;
    public int GridRow { get; set; }
    public int HeightRows { get; set; } = 1;
}
