using System.Globalization;
using System.Net.Mail;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace OJunnySyS.Web.Presentation;

/// <summary>Una petición de marketing en el formulario no acredita un consentimiento verificado.</summary>
public sealed record LeadDraft(string Name, string Email, string Interest, string Source, string Campaign,
    bool MarketingRequested, bool Repeated);

public static class LeadIntake
{
    public const int MaxCharacters = 64 * 1024;
    public const int MaxRows = 100;

    public static IReadOnlyList<LeadDraft> Parse(string content, string source)
    {
        if (source is not ("Google Forms" or "Facebook" or "Instagram" or "Otro formulario"))
            throw new FormatException("Selecciona una fuente de formulario admitida.");
        if (string.IsNullOrWhiteSpace(content))
            throw new FormatException("Incluye una cabecera y al menos una respuesta.");
        if (content.Length > MaxCharacters)
            throw new FormatException("El archivo supera el límite de 65 536 caracteres.");

        var text = content.TrimStart('\uFEFF', ' ', '\r', '\n');
        using var reader = new StringReader(text);
        using var parser = new TextFieldParser(reader)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(Delimiter(text));

        var drafts = new List<LeadDraft>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var headers = parser.ReadFields() ?? throw new FormatException("Falta la cabecera del formulario.");
            var columns = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < headers.Length; i++)
            {
                var key = HeaderKey(Clean(headers[i], "cabecera", 256, 1));
                if (key.Length == 0)
                    throw new FormatException("Cada columna necesita una cabecera.");
                if (!columns.TryAdd(key, i))
                    throw new FormatException("Hay cabeceras repetidas o dos columnas para el mismo campo.");
            }
            if (!columns.ContainsKey("name") || !columns.ContainsKey("email"))
                throw new FormatException("Incluye las columnas Nombre y Correo electrónico.");

            while (parser.ReadFields() is { } fields)
            {
                if (drafts.Count == MaxRows)
                    throw new FormatException("El lote admite hasta 100 respuestas además de la cabecera.");
                var row = drafts.Count + 2;
                if (fields.Length != headers.Length)
                    throw new FormatException($"Fila {row}. La cantidad de columnas difiere de la cabecera.");

                string Read(string key, string label, int limit) => columns.TryGetValue(key, out var index)
                    ? Clean(fields[index], label, limit, row) : string.Empty;

                var name = Read("name", "nombre", 120);
                var email = Read("email", "correo electrónico", 254);
                if (name.Length == 0 || email.Length == 0)
                    throw new FormatException($"Fila {row}. El nombre y el correo electrónico son obligatorios.");
                if (email.Any(char.IsWhiteSpace) || !MailAddress.TryCreate(email, out var address)
                    || !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
                    || !address.Host.Contains('.') || address.Host.EndsWith('.') || email.Contains("..", StringComparison.Ordinal))
                    throw new FormatException($"Fila {row}. Revisa el formato del correo electrónico.");

                var interest = Read("interest", "interés", 160);
                var campaign = Read("campaign", "campaña", 120);
                var answer = Read("marketing", "respuesta de marketing", 100);
                var requested = answer.Normalize().ToLowerInvariant() is
                    "sí" or "si" or "yes" or "true" or "verdadero" or "1" or "acepto" or "sí, acepto" or "si, acepto";
                drafts.Add(new(name, email, interest, source, campaign, requested, !seen.Add(email)));
            }
        }
        catch (MalformedLineException)
        {
            // No propagar el texto de la respuesta ni la excepción del lector.
            throw new FormatException("No se pudo leer el formulario. Revisa las comillas y el separador.");
        }
        catch (ArgumentException)
        {
            throw new FormatException("El archivo contiene texto inválido. Revisa su codificación.");
        }

        if (drafts.Count == 0) throw new FormatException("Incluye al menos una respuesta bajo la cabecera.");
        return drafts.AsReadOnly();
    }

    private static string Delimiter(string text)
    {
        var quoted = false;
        foreach (var c in text)
        {
            if (c == '"') quoted = !quoted;
            if (quoted) continue;
            if (c is ',' or ';' or '\t') return c.ToString();
            if (c is '\r' or '\n') break;
        }
        throw new FormatException("Separa las columnas con coma, punto y coma o tabulación.");
    }

    private static string Clean(string field, string label, int limit, int row)
    {
        if (field.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is
                UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
            throw new FormatException($"Fila {row}. Retira los caracteres de control del campo de {label}.");
        var value = field.Trim();
        if (value.Length > limit)
            throw new FormatException($"Fila {row}. El campo de {label} admite hasta {limit} caracteres.");
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠')
            throw new FormatException($"Fila {row}. No se admiten fórmulas en el campo de {label}.");
        return value;
    }

    private static string HeaderKey(string header)
    {
        var key = new string(header.Normalize(NormalizationForm.FormD)
            .Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
        return key switch
        {
            "nombre" or "nombrecompleto" or "nombreyapellido" or "nombreyapellidos" or "fullname"
                or "name" or "nombresyapellidos" or "tunombre" or "yourname" => "name",
            "correo" or "correoelectronico" or "direcciondecorreoelectronico" or "email" or "emailaddress"
                or "workemail" or "mail" or "tucorreoelectronico" or "youremail" => "email",
            "interes" or "interest" or "interests" or "producto" or "product" or "productodeinteres"
                or "serviciodeinteres" or "productinterest" or "queproductoteinteresa" or "queteinteresa" => "interest",
            "campana" or "campaign" or "campaignname" or "nombredecampana" or "nombredelacampana"
                or "utmcampaign" => "campaign",
            "aceptamarketing" or "aceptomarketing" or "aceptarecibirmarketing" or "aceptapublicidad"
                or "consentimientodemarketing" or "marketing" or "marketingconsent" or "marketingoptin"
                or "acceptmarketing" or "acceptsmarketing" or "marketingrequested" => "marketing",
            _ => key
        };
    }
}
