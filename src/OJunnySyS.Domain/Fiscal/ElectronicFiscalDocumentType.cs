namespace OJunnySyS.Domain.Fiscal;

public sealed record ElectronicFiscalDocumentType(string Code, string Name);

/// <summary>DGII document type codes shared by fiscal workflows and their user interfaces.</summary>
public static class ElectronicFiscalDocumentTypes
{
    private static readonly IReadOnlyList<ElectronicFiscalDocumentType> Types = Array.AsReadOnly<ElectronicFiscalDocumentType>(
    [
        new("31", "Factura de Crédito Fiscal Electrónica"),
        new("32", "Factura de Consumo Electrónica"),
        new("33", "Nota de Débito Electrónica"),
        new("34", "Nota de Crédito Electrónica"),
        new("41", "Compras Electrónico"),
        new("43", "Gastos Menores Electrónico"),
        new("44", "Regímenes Especiales Electrónico"),
        new("45", "Gubernamental Electrónico"),
        new("46", "Comprobante de Exportaciones Electrónico"),
        new("47", "Comprobante para Pagos al Exterior Electrónico")
    ]);

    private static readonly HashSet<string> Codes = Types.Select(x => x.Code).ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyList<ElectronicFiscalDocumentType> All => Types;

    public static bool IsSupported(string? code) => code is not null && Codes.Contains(code);
}
