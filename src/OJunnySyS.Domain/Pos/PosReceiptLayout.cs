using OJunnySyS.Domain.Common;

namespace OJunnySyS.Domain.Pos;

/// <summary>Optional per-terminal receipt layout overrides. Null values inherit tenant print settings.</summary>
public sealed record PosReceiptLayout
{
    private PosReceiptLayout() { }

    public PosReceiptLayout(int? paperWidthMm, string? design, bool? compactLineSpacing, string? fontFamily,
        int? fontSize, int? marginLeftMm, int? marginRightMm, bool? showCustomer, bool? showSku, bool? showTax,
        bool? showUnitPrice, bool? showLineTotals)
    {
        if (paperWidthMm is not null and not (58 or 78 or 80 or 210)) throw new DomainException("El papel del recibo debe ser 58, 78, 80 o 210 mm.");
        if (design is not null && design is not ("classic" or "minimal" or "detailed")) throw new DomainException("El diseño de recibo no es válido.");
        if (fontFamily is not null && fontFamily is not ("classic" or "modern" or "compact")) throw new DomainException("La tipografía del recibo no es válida.");
        if (fontSize is not null and not (11 or 12 or 13)) throw new DomainException("El tamaño de letra del recibo debe ser 11, 12 o 13 puntos.");
        if (marginLeftMm is < 0 or > 20 || marginRightMm is < 0 or > 20) throw new DomainException("Los márgenes del recibo deben estar entre 0 y 20 mm.");
        PaperWidthMm = paperWidthMm;
        Design = design;
        CompactLineSpacing = compactLineSpacing;
        FontFamily = fontFamily;
        FontSize = fontSize;
        MarginLeftMm = marginLeftMm;
        MarginRightMm = marginRightMm;
        ShowCustomer = showCustomer;
        ShowSku = showSku;
        ShowTax = showTax;
        ShowUnitPrice = showUnitPrice;
        ShowLineTotals = showLineTotals;
    }

    public int? PaperWidthMm { get; private set; }
    public string? Design { get; private set; }
    public bool? CompactLineSpacing { get; private set; }
    public string? FontFamily { get; private set; }
    public int? FontSize { get; private set; }
    public int? MarginLeftMm { get; private set; }
    public int? MarginRightMm { get; private set; }
    public bool? ShowCustomer { get; private set; }
    public bool? ShowSku { get; private set; }
    public bool? ShowTax { get; private set; }
    public bool? ShowUnitPrice { get; private set; }
    public bool? ShowLineTotals { get; private set; }

    /// <summary>Returns false when EF materialized an empty owned value from a legacy row with no overrides.</summary>
    public bool HasOverrides => PaperWidthMm is not null || Design is not null || CompactLineSpacing is not null ||
        FontFamily is not null || FontSize is not null || MarginLeftMm is not null || MarginRightMm is not null ||
        ShowCustomer is not null || ShowSku is not null || ShowTax is not null || ShowUnitPrice is not null || ShowLineTotals is not null;
}
