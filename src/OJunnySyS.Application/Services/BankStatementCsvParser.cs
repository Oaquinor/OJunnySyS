using System.Globalization;
using OJunnySyS.Application.Contracts;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Application.Services;

public enum BankCsvDateFormat { YearMonthDay, DayMonthYear, MonthDayYear }
public enum BankCsvNumberFormat { DecimalPoint, DecimalComma }

public sealed record BankCsvTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows, char Delimiter);
public sealed record BankCsvMapping(int DateColumn, int DescriptionColumn, int AmountColumn, int? ReferenceColumn,
    BankCsvDateFormat DateFormat, BankCsvNumberFormat NumberFormat, int? DebitColumn = null, int? CreditColumn = null);
public sealed record BankCsvParseResult(IReadOnlyList<BankStatementLineRequest> Lines, IReadOnlyList<string> Errors);

/// <summary>Reads bank statement CSV files without persisting the original upload.</summary>
public static class BankStatementCsvParser
{
    public const int MaximumRows = 5000;
    public const int MaximumCharacters = 2_000_000;

    public static BankCsvMapping SuggestMapping(BankCsvTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var date = FindColumn(table.Headers, ["fecha", "date", "posting date", "transaction date"]);
        var description = FindColumn(table.Headers, ["descripción", "descripcion", "description", "detail", "concepto"]);
        var amount = FindColumn(table.Headers, ["importe", "amount", "monto", "valor", "total"]);
        var debit = FindOptionalColumn(table.Headers, ["debit", "debe", "debito", "withdrawal", "cargo"]);
        var credit = FindOptionalColumn(table.Headers, ["credit", "haber", "credito", "deposit", "abono"]);
        var reference = FindOptionalColumn(table.Headers, ["referencia", "reference", "ref", "documento"]);
        var numberSample = SampleColumn(table.Rows, debit ?? amount);
        if (string.IsNullOrWhiteSpace(numberSample) && credit is { } creditColumn)
            numberSample = SampleColumn(table.Rows, creditColumn);
        var dateSample = table.Rows.Select(row => row.ElementAtOrDefault(date)?.Trim())
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

        return new BankCsvMapping(date, description, amount, reference, SuggestDateFormat(dateSample),
            SuggestNumberFormat(numberSample, table.Delimiter), debit, credit);
    }

    public static BankCsvTable ReadTable(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length > MaximumCharacters) throw new DomainException("El archivo CSV no puede superar 2 MB de texto.");
        content = content.TrimStart('\uFEFF');
        var delimiter = DetectDelimiter(content);
        var records = ParseRecords(content, delimiter).Where(row => row.Any(cell => !string.IsNullOrWhiteSpace(cell))).ToList();
        if (records.Count < 2) throw new DomainException("El archivo necesita una fila de encabezados y al menos un movimiento.");
        var headers = records[0].Select(x => x.Trim()).ToArray();
        if (headers.Length < 3) throw new DomainException("El CSV debe tener al menos tres columnas para fecha, descripción e importe.");
        var rows = records.Skip(1).Select(x => (IReadOnlyList<string>)x).ToArray();
        if (rows.Length > MaximumRows) throw new DomainException($"El CSV supera el máximo de {MaximumRows:N0} movimientos.");
        return new BankCsvTable(headers, rows, delimiter);
    }

    public static BankCsvParseResult MapLines(BankCsvTable table, BankCsvMapping mapping)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(mapping);
        EnsureColumn(mapping.DateColumn, table.Headers.Count, "fecha");
        EnsureColumn(mapping.DescriptionColumn, table.Headers.Count, "descripción");
        var splitDebitCredit = mapping.DebitColumn is not null || mapping.CreditColumn is not null;
        if (splitDebitCredit && (mapping.DebitColumn is null || mapping.CreditColumn is null))
            throw new DomainException("Selecciona las columnas de débito y crédito, o usa una sola columna con signo.");
        if (splitDebitCredit)
        {
            EnsureColumn(mapping.DebitColumn!.Value, table.Headers.Count, "débito");
            EnsureColumn(mapping.CreditColumn!.Value, table.Headers.Count, "crédito");
        }
        else EnsureColumn(mapping.AmountColumn, table.Headers.Count, "importe");
        var amountColumns = splitDebitCredit ? new[] { mapping.DebitColumn!.Value, mapping.CreditColumn!.Value } : [mapping.AmountColumn];
        if (mapping.DateColumn == mapping.DescriptionColumn || amountColumns.Contains(mapping.DateColumn) || amountColumns.Contains(mapping.DescriptionColumn)
            || amountColumns.Distinct().Count() != amountColumns.Length)
            throw new DomainException("Asigna una columna distinta para fecha, descripción e importe.");
        if (mapping.ReferenceColumn is { } referenceColumn)
        {
            EnsureColumn(referenceColumn, table.Headers.Count, "referencia");
            if (new[] { mapping.DateColumn, mapping.DescriptionColumn }.Concat(amountColumns).Contains(referenceColumn))
                throw new DomainException("La referencia debe usar una columna diferente a fecha, descripción e importe.");
        }

        var lines = new List<BankStatementLineRequest>(table.Rows.Count);
        var errors = new List<string>();
        for (var i = 0; i < table.Rows.Count; i++)
        {
            var row = table.Rows[i];
            var recordNumber = i + 2;
            if (row.Count < table.Headers.Count)
            {
                errors.Add($"Fila {recordNumber}: faltan columnas.");
                continue;
            }
            var dateText = row[mapping.DateColumn].Trim();
            var description = row[mapping.DescriptionColumn].Trim();
            if (!TryParseDate(dateText, mapping.DateFormat, out var date))
            {
                errors.Add($"Fila {recordNumber}: la fecha '{dateText}' no coincide con el formato seleccionado.");
                continue;
            }
            if (description.Length is < 2 or > 180)
            {
                errors.Add($"Fila {recordNumber}: la descripción debe tener entre 2 y 180 caracteres.");
                continue;
            }
            var amountText = splitDebitCredit
                ? $"débito '{row[mapping.DebitColumn!.Value].Trim()}', crédito '{row[mapping.CreditColumn!.Value].Trim()}'"
                : $"'{row[mapping.AmountColumn].Trim()}'";
            if (!TryParseMappedAmount(row, mapping, splitDebitCredit, out var amount) || amount == 0 || amount != decimal.Round(amount, 2))
            {
                errors.Add($"Fila {recordNumber}: el importe {amountText} no es válido, es ambiguo o tiene más de dos decimales.");
                continue;
            }
            var reference = mapping.ReferenceColumn is { } index ? row[index].Trim() : null;
            if (reference?.Length > 120)
            {
                errors.Add($"Fila {recordNumber}: la referencia no puede superar 120 caracteres.");
                continue;
            }
            lines.Add(new BankStatementLineRequest(date, description, amount, reference));
        }
        return new BankCsvParseResult(lines, errors);
    }

    private static char DetectDelimiter(string content)
    {
        var first = content.AsSpan();
        var quote = false;
        var candidates = new Dictionary<char, int> { [','] = 0, [';'] = 0, ['\t'] = 0, ['|'] = 0 };
        for (var i = 0; i < first.Length && first[i] is not '\r' and not '\n'; i++)
        {
            if (first[i] == '"')
            {
                if (quote && i + 1 < first.Length && first[i + 1] == '"') { i++; continue; }
                quote = !quote;
            }
            else if (!quote && candidates.ContainsKey(first[i])) candidates[first[i]]++;
        }
        return candidates.OrderByDescending(x => x.Value).First().Value > 0
            ? candidates.OrderByDescending(x => x.Value).First().Key
            : throw new DomainException("No se pudo identificar separador de columnas en el CSV.");
    }

    private static List<string[]> ParseRecords(string content, char delimiter)
    {
        var records = new List<string[]>();
        var row = new List<string>();
        var field = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < content.Length; i++)
        {
            var ch = content[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; }
                else if (ch == '"') quoted = false;
                else field.Append(ch);
                continue;
            }
            if (ch == '"' && field.Length == 0) { quoted = true; continue; }
            if (ch == delimiter) { row.Add(field.ToString()); field.Clear(); continue; }
            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                records.Add(row.ToArray()); row.Clear();
                continue;
            }
            field.Append(ch);
        }
        if (quoted) throw new DomainException("El CSV contiene un campo entre comillas sin cerrar.");
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); records.Add(row.ToArray()); }
        return records;
    }

    private static bool TryParseDate(string text, BankCsvDateFormat format, out DateOnly date)
    {
        var patterns = format switch
        {
            BankCsvDateFormat.YearMonthDay => new[] { "yyyy-MM-dd", "yyyy/MM/dd", "yyyyMMdd", "yyyy-MM-dd HH:mm:ss", "yyyy/MM/dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK" },
            BankCsvDateFormat.DayMonthYear => new[] { "dd/MM/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "dd/MM/yyyy HH:mm:ss", "dd-MM-yyyy HH:mm:ss", "dd.MM.yyyy HH:mm:ss" },
            _ => new[] { "MM/dd/yyyy", "MM-dd-yyyy", "MM/dd/yyyy HH:mm:ss", "MM-dd-yyyy HH:mm:ss" }
        };
        if (DateTime.TryParseExact(text, patterns, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
        {
            date = DateOnly.FromDateTime(parsed);
            return true;
        }
        date = default;
        return false;
    }

    private static bool TryParseAmount(string text, BankCsvNumberFormat format, out decimal amount)
    {
        text = text.Replace("\u00a0", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal);
        if (format == BankCsvNumberFormat.DecimalComma)
            text = text.Replace(".", "", StringComparison.Ordinal).Replace(',', '.');
        else
            text = text.Replace(",", "", StringComparison.Ordinal);
        return decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out amount);
    }

    private static bool TryParseMappedAmount(IReadOnlyList<string> row, BankCsvMapping mapping, bool splitDebitCredit, out decimal amount)
    {
        if (!splitDebitCredit) return TryParseAmount(row[mapping.AmountColumn].Trim(), mapping.NumberFormat, out amount);

        var debitText = row[mapping.DebitColumn!.Value].Trim();
        var creditText = row[mapping.CreditColumn!.Value].Trim();
        if (debitText.Length == 0) debitText = "0";
        if (creditText.Length == 0) creditText = "0";
        if (!TryParseAmount(debitText, mapping.NumberFormat, out var debit)
            || !TryParseAmount(creditText, mapping.NumberFormat, out var credit)
            || debit < 0 || credit < 0 || (debit != 0 && credit != 0))
        {
            amount = 0;
            return false;
        }

        amount = credit - debit;
        return true;
    }

    private static void EnsureColumn(int index, int count, string label)
    {
        if (index < 0 || index >= count) throw new DomainException($"Selecciona una columna válida para {label}.");
    }

    private static int FindColumn(IReadOnlyList<string> headers, IReadOnlyList<string> aliases)
        => FindOptionalColumn(headers, aliases) ?? 0;

    private static int? FindOptionalColumn(IReadOnlyList<string> headers, IReadOnlyList<string> aliases)
    {
        for (var index = 0; index < headers.Count; index++)
            if (aliases.Any(alias => NormalizeHeader(headers[index]) == NormalizeHeader(alias))) return index;
        for (var index = 0; index < headers.Count; index++)
            if (aliases.Any(alias => NormalizeHeader(alias).Length >= 5 && NormalizeHeader(headers[index]).Contains(NormalizeHeader(alias), StringComparison.Ordinal))) return index;
        return null;
    }

    private static string NormalizeHeader(string value) => string.Concat(value.Normalize(System.Text.NormalizationForm.FormD)
        .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.NonSpacingMark
            && char.IsLetterOrDigit(character))
        .Select(char.ToLowerInvariant));

    private static string SampleColumn(IReadOnlyList<IReadOnlyList<string>> rows, int column)
        => rows.Select(row => row.ElementAtOrDefault(column)?.Trim()).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;

    private static BankCsvDateFormat SuggestDateFormat(string value)
    {
        if (TryParseDate(value, BankCsvDateFormat.YearMonthDay, out _)) return BankCsvDateFormat.YearMonthDay;
        if (TryParseDate(value, BankCsvDateFormat.MonthDayYear, out _))
        {
            var components = value.Split('/', '-', '.');
            if (components.Length >= 3 && int.TryParse(components[0], out var first) && first <= 12
                && int.TryParse(components[1], out var second) && second > 12) return BankCsvDateFormat.MonthDayYear;
        }
        return BankCsvDateFormat.DayMonthYear;
    }

    private static BankCsvNumberFormat SuggestNumberFormat(string value, char delimiter)
    {
        var lastComma = value.LastIndexOf(',');
        var lastPoint = value.LastIndexOf('.');
        if (lastComma >= 0 && lastPoint >= 0) return lastComma > lastPoint ? BankCsvNumberFormat.DecimalComma : BankCsvNumberFormat.DecimalPoint;
        if (lastComma >= 0 && value.Length - lastComma - 1 is 1 or 2) return BankCsvNumberFormat.DecimalComma;
        if (lastPoint >= 0 && value.Length - lastPoint - 1 is 1 or 2) return BankCsvNumberFormat.DecimalPoint;
        return delimiter == ';' ? BankCsvNumberFormat.DecimalComma : BankCsvNumberFormat.DecimalPoint;
    }
}
