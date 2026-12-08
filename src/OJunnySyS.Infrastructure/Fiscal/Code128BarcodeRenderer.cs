using OJunnySyS.Application.Abstractions;
using ZXing;
using ZXing.Common;

namespace OJunnySyS.Infrastructure.Fiscal;

public sealed class Code128BarcodeRenderer : IBarcodeRenderer
{
    public string RenderSvg(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.Length > 80 || value.Any(character => character < ' ' || character > '~'))
            throw new ArgumentException("Code 128 admite hasta 80 caracteres ASCII imprimibles.", nameof(value));
        var writer = new BarcodeWriterSvg
        {
            Format = BarcodeFormat.CODE_128,
            Options = new EncodingOptions { Width = Math.Max(320, value.Length * 24 + 80), Height = 96, Margin = 20, PureBarcode = true }
        };
        using var reader = System.Xml.XmlReader.Create(new StringReader(writer.Write(value).Content),
            new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null });
        var svg = System.Xml.Linq.XDocument.Load(reader);
        var root = svg.Root!;
        root.AddFirst(new System.Xml.Linq.XElement(root.Name.Namespace + "rect",
            new System.Xml.Linq.XAttribute("width", "100%"), new System.Xml.Linq.XAttribute("height", "100%"),
            new System.Xml.Linq.XAttribute("fill", "white")));
        return root.ToString(System.Xml.Linq.SaveOptions.DisableFormatting);
    }
}
