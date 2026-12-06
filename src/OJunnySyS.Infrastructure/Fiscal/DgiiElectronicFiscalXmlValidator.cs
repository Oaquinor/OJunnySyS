using System.Reflection;
using System.Xml;
using System.Xml.Schema;
using OJunnySyS.Domain.Common;

namespace OJunnySyS.Infrastructure.Fiscal;

public sealed class DgiiElectronicFiscalXmlValidator
{
    private const long MaximumXmlCharacters = 2_000_000;
    private static readonly Lazy<IReadOnlyDictionary<string, XmlSchemaSet>> Schemas = new(LoadSchemas,
        LazyThreadSafetyMode.ExecutionAndPublication);

    public void ValidateElectronicFiscalXml(string documentType, string xml, bool allowUnsignedDocument = false)
    {
        var schemaName = documentType switch
        {
            "31" or "32" or "33" or "34" or "41" or "43" or "44" or "45" or "46" or "47" => $"ECF{documentType}",
            "RFCE32" => "RFCE32",
            "ARECF" => "ARECF",
            "ACECF" => "ACECF",
            _ => throw new DomainException("El tipo de documento fiscal no tiene un XSD DGII configurado.")
        };
        if (string.IsNullOrWhiteSpace(xml) || xml.Length > MaximumXmlCharacters)
            throw new DomainException("El XML está vacío o supera el máximo de 2 MB.");
        var validationXml = allowUnsignedDocument ? AddSignaturePlaceholderForValidation(xml) : xml;

        var errors = new List<string>();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaximumXmlCharacters,
            MaxCharactersFromEntities = 0,
            ValidationType = ValidationType.Schema,
            Schemas = Schemas.Value[schemaName],
            ValidationFlags = XmlSchemaValidationFlags.ProcessIdentityConstraints | XmlSchemaValidationFlags.ReportValidationWarnings
        };
        settings.ValidationEventHandler += (_, args) =>
        {
            if (errors.Count < 8) errors.Add($"Línea {args.Exception?.LineNumber ?? 0}: {args.Message}");
        };
        try
        {
            using var input = new StringReader(validationXml);
            using var reader = XmlReader.Create(input, settings);
            while (reader.Read()) { }
        }
        catch (XmlException ex)
        {
            throw new DomainException($"El XML fiscal no es válido: línea {ex.LineNumber}, posición {ex.LinePosition}.");
        }
        if (errors.Count != 0) throw new DomainException("El XML no cumple el XSD vigente de la DGII: " + string.Join("; ", errors));
    }

    private static string AddSignaturePlaceholderForValidation(string xml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
            MaxCharactersInDocument = MaximumXmlCharacters, MaxCharactersFromEntities = 0 };
        var document = new XmlDocument { XmlResolver = null };
        using (var input = new StringReader(xml))
        using (var reader = XmlReader.Create(input, settings)) document.Load(reader);
        var root = document.DocumentElement ?? throw new DomainException("El XML fiscal no tiene un elemento raíz.");
        if (root.ChildNodes.OfType<XmlElement>().Any(element => element.LocalName == "Signature" && element.NamespaceURI == "http://www.w3.org/2000/09/xmldsig#"))
            return xml;
        root.AppendChild(document.CreateElement("ds", "Signature", "http://www.w3.org/2000/09/xmldsig#"));
        return document.OuterXml;
    }

    private static IReadOnlyDictionary<string, XmlSchemaSet> LoadSchemas()
    {
        var assembly = typeof(DgiiElectronicFiscalXmlValidator).Assembly;
        var names = new[] { "ECF31", "ECF32", "ECF33", "ECF34", "ECF41", "ECF43", "ECF44", "ECF45", "ECF46", "ECF47", "RFCE32", "ARECF", "ACECF" };
        var schemas = new Dictionary<string, XmlSchemaSet>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var resourceName = $"OJunnySyS.Infrastructure.Fiscal.Xsd.{name}.xsd";
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Falta el esquema oficial incrustado {resourceName}.");
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var set = new XmlSchemaSet { XmlResolver = null };
            set.Add(null, reader);
            set.Compile();
            schemas.Add(name, set);
        }
        return schemas;
    }
}
