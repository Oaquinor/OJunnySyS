using System.Xml.Linq;
using OJunnySyS.Application.Abstractions;
using OJunnySyS.Application.Contracts;

namespace OJunnySyS.Infrastructure.Fiscal;

/// <summary>Reads the official municipality/province codes directly from the embedded DGII e-CF schema.</summary>
public sealed class DgiiElectronicFiscalLocationCatalog : IElectronicFiscalLocationCatalog
{
    private static readonly Lazy<IReadOnlyList<ElectronicFiscalLocationOption>> Locations = new(Load,
        LazyThreadSafetyMode.ExecutionAndPublication);

    public IReadOnlyList<ElectronicFiscalLocationOption> GetProvinces() => Locations.Value
        .Where(x => x.Code.EndsWith("0000", StringComparison.Ordinal)).ToArray();

    public IReadOnlyList<ElectronicFiscalLocationOption> GetMunicipalities(string provinceCode)
    {
        if (string.IsNullOrWhiteSpace(provinceCode) || provinceCode.Length != 6) return [];
        var prefix = provinceCode[..2];
        return Locations.Value.Where(x => x.Code.StartsWith(prefix, StringComparison.Ordinal) &&
            !x.Code.EndsWith("0000", StringComparison.Ordinal)).ToArray();
    }

    public bool IsValid(string provinceCode, string municipalityCode) =>
        GetProvinces().Any(x => x.Code == provinceCode) &&
        GetMunicipalities(provinceCode).Any(x => x.Code == municipalityCode);

    public string GetName(string code) => Locations.Value.FirstOrDefault(x => x.Code == code)?.Name
        ?? throw new InvalidOperationException("El código geográfico no pertenece al catálogo DGII.");

    private static IReadOnlyList<ElectronicFiscalLocationOption> Load()
    {
        var assembly = typeof(DgiiElectronicFiscalLocationCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream("OJunnySyS.Infrastructure.Fiscal.Xsd.ECF31.xsd")
            ?? throw new InvalidOperationException("No se encontró el catálogo geográfico oficial del XSD DGII e-CF31.");
        var schema = XDocument.Load(stream, LoadOptions.SetLineInfo);
        var simpleType = schema.Descendants().FirstOrDefault(x => x.Name.LocalName == "simpleType" &&
            (string?)x.Attribute("name") == "ProvinciaMunicipioType")
            ?? throw new InvalidOperationException("El XSD e-CF31 no contiene el tipo oficial de provincia y municipio.");
        var restriction = simpleType.Elements().FirstOrDefault(x => x.Name.LocalName == "restriction")
            ?? throw new InvalidOperationException("El catálogo geográfico del XSD e-CF31 no tiene restricciones.");
        var options = new List<ElectronicFiscalLocationOption>();
        var nodes = restriction.Nodes().ToArray();
        for (var index = 0; index < nodes.Length; index++)
        {
            if (nodes[index] is not XElement element || element.Name.LocalName != "enumeration" ||
                element.Attribute("value")?.Value is not { Length: 6 } code) continue;
            var label = index + 1 < nodes.Length && nodes[index + 1] is XComment comment
                ? comment.Value.Trim().Trim('-', ' ', '\t')
                : code;
            options.Add(new(code, label));
        }
        if (options.Count == 0 || options.Any(x => !x.Code.All(char.IsDigit)))
            throw new InvalidOperationException("El catálogo geográfico oficial DGII no contiene códigos válidos.");
        return options;
    }
}
