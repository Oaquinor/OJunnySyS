using System.Xml.Linq;
using OJunnySyS.Infrastructure.Fiscal;
using ZXing;
using ZXing.Common;

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class Code128BarcodeRendererTests
{
    [TestMethod]
    public void Svg_barcode_decodes_to_the_original_document_number()
    {
        const string value = "POS-2026-001234";
        var svg = XDocument.Parse(new Code128BarcodeRenderer().RenderSvg(value)).Root!;
        var dimensions = svg.Attribute("viewBox")!.Value.Split(' ').Select(int.Parse).ToArray();
        var width = dimensions[2]; var height = dimensions[3];
        var pixels = Enumerable.Repeat((byte)255, width * height * 3).ToArray();
        foreach (var rectangle in svg.Elements().Where(x => x.Name.LocalName == "rect" && x.Attribute("fill")?.Value != "white"))
        {
            int Attribute(string name) => int.Parse(rectangle.Attribute(name)!.Value);
            for (var y = Attribute("y"); y < Attribute("y") + Attribute("height"); y++)
                for (var x = Attribute("x"); x < Attribute("x") + Attribute("width"); x++)
                    Array.Clear(pixels, (y * width + x) * 3, 3);
        }
        var source = new RGBLuminanceSource(pixels, width, height, RGBLuminanceSource.BitmapFormat.RGB24);
        var result = new MultiFormatReader().decode(new BinaryBitmap(new HybridBinarizer(source)));
        Assert.IsNotNull(result);
        Assert.AreEqual(value, result.Text);
        Assert.AreEqual(BarcodeFormat.CODE_128, result.BarcodeFormat);
    }

    [TestMethod]
    public void Invalid_content_is_rejected_instead_of_producing_an_unreadable_symbol()
    {
        var renderer = new Code128BarcodeRenderer();
        foreach (var value in new[] { "", "café", "linea\nsegunda", new string('A', 81) })
            Assert.Throws<ArgumentException>(() => renderer.RenderSvg(value));
    }
}
