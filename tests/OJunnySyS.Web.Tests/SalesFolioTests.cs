using System.Text.RegularExpressions;
using OJunnySyS.Infrastructure.Persistence;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class SalesFolioTests
{
    [TestMethod]
    public void Unifies_short_and_padded_references_without_parsing_them_as_machine_integers()
    {
        foreach (var term in new[] { "1", "000001", "#1", " #000001 ", "# 1", "VT-1", "vt-000001", " Vt-01 " })
            Assert.AreEqual("1", SalesFolio.FromSearch(term));
        Assert.AreEqual("9223372036854775806", SalesFolio.FromSearch("#9223372036854775806"));
        Assert.AreEqual("0", SalesFolio.FromSearch("000"));
    }

    [TestMethod]
    public void Text_and_official_references_keep_the_text_search()
    {
        foreach (var term in new[] { "", "  ", "#", "##1", "VT-", "VT-1X", "VT-#1", "VT-1-2", "1a", "Cliente 1", "NC-MAIN-000001", "V-MAIN-000001", "1.*", "-1", "1.0", "\"1\"" })
            Assert.IsNull(SalesFolio.FromSearch(term));
        Assert.IsNull(SalesFolio.FromSearch(null));
        Assert.IsNull(SalesFolio.FromSearch(new string('9', 65)));
    }

    [TestMethod]
    public void Matches_complete_numeric_suffix_across_registers_without_matching_11_or_101()
    {
        var pattern = SalesFolio.Pattern("000001");
        foreach (var number in new[] { "V-MAIN-000001", "V-CAJA-01-1", "FAC_000000000001", "DOC0001" })
        {
            Assert.AreEqual("1", SalesFolio.FromOfficialNumber(number));
            Assert.IsTrue(Regex.IsMatch(number, pattern));
        }
        foreach (var number in new[] { "V-MAIN-000011", "V-1-000101", "V-MAIN-000010", "V-000001-A", "V-101-000002" })
            Assert.IsFalse(Regex.IsMatch(number, pattern));
        Assert.IsNull(SalesFolio.FromOfficialNumber("MANUAL-A"));
    }
}
