using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Application.Services;

public static partial class ProductCsvImportParser
{
    private const int MaxCsvLength = 2_000_000;
    private const int MaxRows = 500;

    public static (IReadOnlyList<ProductImportRow> Rows, IReadOnlyList<ProductImportIssue> Issues) Parse(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);
        if (csv.Length > MaxCsvLength) throw new InvalidOperationException("El archivo supera el límite de 2 MB.");
        csv = csv.TrimStart('\uFEFF');
        if (string.IsNullOrWhiteSpace(csv)) throw new InvalidOperationException("El archivo CSV está vacío.");
        var firstLine = csv.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        var delimiter = firstLine.Count(x => x == ';') > firstLine.Count(x => x == ',') ? ';' : ',';
        var records = ReadRecords(csv, delimiter);
        if (records.Count < 2) throw new InvalidOperationException("El archivo debe incluir encabezados y al menos una fila de productos.");
        if (records.Count - 1 > MaxRows) throw new InvalidOperationException($"El límite es de {MaxRows} productos por importación.");

        var headers = records[0].Fields.Select(NormalizeHeader).ToArray();
        var skuIndex = HeaderIndex(headers, "sku", "codigo", "codigoproducto");
        var nameIndex = HeaderIndex(headers, "nombre", "name", "producto");
        var groupIndex = HeaderIndex(headers, "grupo", "group", "categoria", "category");
        var subgroupIndex = HeaderIndex(headers, "subgrupo", "subgroup", "subcategoria");
        var priceIndex = HeaderIndex(headers, "precio", "price", "preciodeventa");
        var barcodeIndex = HeaderIndex(headers, "codigodebarras", "barcode", "ean", "upc");
        var taxIndex = HeaderIndex(headers, "impuesto", "impuestoporcentaje", "tasadeimpuesto", "taxrate");
        var variantFamilyIndex = HeaderIndex(headers, "familia", "familiadevariantes", "variantfamily", "variantgroup");
        var variantLabelIndex = HeaderIndex(headers, "variante", "atributos", "variant", "variantlabel");
        var missing = new List<string>();
        if (skuIndex < 0) missing.Add("SKU");
        if (nameIndex < 0) missing.Add("Nombre");
        if (priceIndex < 0) missing.Add("Precio");
        if (missing.Count > 0) throw new InvalidOperationException($"Faltan columnas obligatorias: {string.Join(", ", missing)}.");

        var rows = new List<ProductImportRow>();
        var issues = new List<ProductImportIssue>();
        foreach (var record in records.Skip(1))
        {
            if (record.Fields.All(string.IsNullOrWhiteSpace)) continue;
            var sku = Value(record, skuIndex); var name = Value(record, nameIndex);
            var priceText = Value(record, priceIndex);
            var group = groupIndex < 0 ? "General" : Value(record, groupIndex);
            var subgroup = subgroupIndex < 0 ? null : NullIfEmpty(Value(record, subgroupIndex));
            var barcode = barcodeIndex < 0 ? null : NullIfEmpty(Value(record, barcodeIndex));
            var taxText = taxIndex < 0 ? null : NullIfEmpty(Value(record, taxIndex));
            var variantFamily = variantFamilyIndex < 0 ? null : NullIfEmpty(Value(record, variantFamilyIndex));
            var variantLabel = variantLabelIndex < 0 ? null : NullIfEmpty(Value(record, variantLabelIndex));
            var rowErrors = new List<string>();
            if (string.IsNullOrWhiteSpace(sku)) rowErrors.Add("El SKU es obligatorio.");
            if (string.IsNullOrWhiteSpace(name)) rowErrors.Add("El nombre es obligatorio.");
            if (!TryParseAmount(priceText, delimiter, out var price)) rowErrors.Add("El precio no es válido. Usa punto decimal con CSV separado por coma y coma decimal con CSV separado por punto y coma.");
            decimal? tax = null;
            if (taxText is not null)
            {
                if (TryParseAmount(taxText, delimiter, out var parsedTax)) tax = parsedTax / 100m;
                else rowErrors.Add("El impuesto debe ser un porcentaje numérico entre 0 y 100.");
            }
            if (rowErrors.Count > 0)
            {
                foreach (var error in rowErrors) issues.Add(new(record.LineNumber, sku, name, error));
                continue;
            }
            rows.Add(new(record.LineNumber, sku, name, string.IsNullOrWhiteSpace(group) ? "General" : group,
                subgroup, price, barcode, tax, variantFamily, variantLabel));
        }
        if (rows.Count == 0 && issues.Count == 0) throw new InvalidOperationException("El CSV no contiene filas de producto.");
        return (rows, issues);
    }

    private static List<CsvRecord> ReadRecords(string input, char delimiter)
    {
        var records = new List<CsvRecord>(); var fields = new List<string>(); var field = new StringBuilder();
        var inQuotes = false; var line = 1; var recordLine = 1;
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < input.Length && input[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') inQuotes = false;
                else { field.Append(c); if (c == '\n') line++; }
                continue;
            }
            if (c == '"' && field.Length == 0) { inQuotes = true; continue; }
            if (c == delimiter) { fields.Add(field.ToString().Trim()); field.Clear(); continue; }
            if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < input.Length && input[i + 1] == '\n') i++;
                fields.Add(field.ToString().Trim()); field.Clear(); records.Add(new(recordLine, fields)); fields = [];
                line++; recordLine = line; continue;
            }
            field.Append(c);
        }
        if (inQuotes) throw new InvalidOperationException($"Hay una comilla sin cerrar desde la línea {recordLine}.");
        if (field.Length > 0 || fields.Count > 0) { fields.Add(field.ToString().Trim()); records.Add(new(recordLine, fields)); }
        return records;
    }

    private static int HeaderIndex(IReadOnlyList<string> headers, params string[] aliases) =>
        headers.Select((value, index) => (value, index)).Where(x => aliases.Contains(x.value, StringComparer.Ordinal))
            .Select(x => x.index).DefaultIfEmpty(-1).First();

    private static string NormalizeHeader(string value)
    {
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var withoutMarks = new string(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        return NonAlphaNumericRegex().Replace(withoutMarks.ToLowerInvariant(), "");
    }

    private static string Value(CsvRecord record, int index) => index < record.Fields.Count ? record.Fields[index] : "";
    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TryParseAmount(string value, char delimiter, out decimal amount)
    {
        var normalized = value.Trim().Replace(" ", "");
        var comma = normalized.LastIndexOf(','); var dot = normalized.LastIndexOf('.');
        if (comma >= 0 && dot >= 0)
        {
            var decimalSeparator = comma > dot ? ',' : '.';
            var groupingSeparator = decimalSeparator == ',' ? '.' : ',';
            normalized = normalized.Replace(groupingSeparator.ToString(), "");
            if (decimalSeparator == ',') normalized = normalized.Replace(',', '.');
            return decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
        }
        if (comma >= 0 && delimiter == ';') normalized = normalized.Replace(',', '.');
        if (comma >= 0 && delimiter == ',') { amount = 0m; return false; }
        if (decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount)) return true;
        amount = 0m; return false;
    }

    [GeneratedRegex("[^a-z0-9]")]
    private static partial Regex NonAlphaNumericRegex();

    private sealed record CsvRecord(int LineNumber, IReadOnlyList<string> Fields);
}
