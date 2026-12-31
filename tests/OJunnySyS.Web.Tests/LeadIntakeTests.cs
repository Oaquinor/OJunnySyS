using OJunnySyS.Web.Presentation;

namespace OJunnySyS.Web.Tests;

[TestClass]
public sealed class LeadIntakeTests
{
    private const string Header = "Nombre,Correo electrónico,Interés,Campaña,Acepta marketing\n";
    private const string Minimal = "Nombre,Correo\nPrueba,uno@example.test";

    [TestMethod]
    public void Google_accepts_BOM_accents_quoted_delimiters_and_escaped_quotes()
    {
        var input = "\uFEFF\"Marca temporal, UTC\",Nombre completo,Dirección de correo electrónico,Interés,Campaña,Acepta marketing\r\n"
            + "2026-01-01,\"Ejemplo, Uno\", uno@example.test ,\"Curso \"\"A\"\", básico\",Inicio,\"Sí, acepto\"\r\n";
        var drafts = LeadIntake.Parse(input, "Google Forms");
        Assert.HasCount(1, drafts);
        Assert.AreEqual(new LeadDraft("Ejemplo, Uno", "uno@example.test", "Curso \"A\", básico",
            "Google Forms", "Inicio", true, false), drafts[0]);
    }

    [TestMethod]
    [DataRow("Instagram")]
    [DataRow("Facebook")]
    public void Meta_tsv_keeps_every_reply_and_flags_only_later_occurrences(string source)
    {
        var input = "id\tfull_name\temail\tproduct_interest\tcampaign_name\tmarketing_opt_in\tphone_number\n"
            + "1\tPrueba A\tUNO@example.test\tA\tEnero\tyes\t+000\n"
            + "2\tPrueba B\tuno@EXAMPLE.TEST\tB\tFebrero\tno\t+000\n"
            + "3\tPrueba C\totro@example.test\tC\tMarzo\t\t+000";
        var drafts = LeadIntake.Parse(input, source);
        Assert.HasCount(3, drafts);
        Assert.IsFalse(drafts[0].Repeated);
        Assert.IsTrue(drafts[0].MarketingRequested);
        Assert.AreEqual(new LeadDraft("Prueba B", "uno@EXAMPLE.TEST", "B", source, "Febrero", false, true), drafts[1]);
        Assert.IsFalse(drafts[2].Repeated);
        Assert.IsFalse(drafts[2].MarketingRequested);
    }

    [TestMethod]
    public void Missing_optional_fields_remain_empty_without_marketing()
    {
        var result = LeadIntake.Parse("NAME;E-mail address\n Ejemplo ;uno@example.test", "Otro formulario");
        Assert.AreEqual(new LeadDraft("Ejemplo", "uno@example.test", "", "Otro formulario", "", false, false), result[0]);
    }

    [TestMethod]
    [DataRow("SÍ", true)]
    [DataRow("si", true)]
    [DataRow("1", true)]
    [DataRow("TRUE", true)]
    [DataRow("no", false)]
    [DataRow("false", false)]
    [DataRow("", false)]
    [DataRow("Sí si me llaman antes", false)]
    [DataRow("No acepto", false)]
    [DataRow("yes?", false)]
    public void Only_explicit_answers_request_marketing(string answer, bool expected)
    {
        var draft = LeadIntake.Parse(Header + "Prueba,uno@example.test,,," + answer, "Google Forms")[0];
        Assert.AreEqual(expected, draft.MarketingRequested);
    }

    [TestMethod]
    [DataRow("facebook")]
    [DataRow("Google Forms ")]
    [DataRow("Otro")]
    [DataRow("")]
    public void Source_is_an_exact_allowlist(string source) =>
        Assert.ThrowsExactly<FormatException>(() => LeadIntake.Parse(Minimal, source));

    [TestMethod]
    [DataRow("")]
    [DataRow("Nombre,Correo")]
    [DataRow("Correo,Campaña\na@example.test,B")]
    [DataRow("Name,Interest\nEjemplo,B")]
    [DataRow("Nombre,Correo,Email\nEjemplo,a@example.test,b@example.test")]
    [DataRow("Nombre,Correo,Interés,INTERES\nEjemplo,a@example.test,A,B")]
    [DataRow("Nombre,Correo,id,ID\nEjemplo,a@example.test,1,2")]
    [DataRow("Nombre,Correo\nEjemplo")]
    [DataRow("Nombre,Correo\nEjemplo,a@example.test,extra")]
    [DataRow("Nombre,Correo\n ,a@example.test")]
    [DataRow("Nombre,Correo\nEjemplo,")]
    [DataRow("Nombre,Correo\n\"Ejemplo,a@example.test")]
    public void Rejects_ambiguous_or_malformed_input(string input) =>
        Assert.ThrowsExactly<FormatException>(() => LeadIntake.Parse(input, "Google Forms"));

    [TestMethod]
    [DataRow("sin-arroba")]
    [DataRow("cuenta@")]
    [DataRow("uno@ejemplo")]
    [DataRow("Texto <uno@example.test>")]
    [DataRow("uno@example..test")]
    [DataRow("uno @example.test")]
    public void Email_errors_do_not_expose_personal_fields(string value)
    {
        var ex = Assert.ThrowsExactly<FormatException>(() =>
            LeadIntake.Parse(Minimal + "\nNombrePrivado," + value, "Otro formulario"));
        StringAssert.Contains(ex.Message, "Fila 3");
        Assert.IsFalse(ex.ToString().Contains(value, StringComparison.Ordinal));
        Assert.IsFalse(ex.ToString().Contains("NombrePrivado", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("  =1+1,a@example.test,,,")]
    [DataRow("Ejemplo,+uno@example.test,,,")]
    [DataRow("Ejemplo,a@example.test,-2,,")]
    [DataRow("Ejemplo,a@example.test,,@dato,")]
    [DataRow("Ejemplo,a@example.test,,,＝1")]
    [DataRow("Ejemplo,a@example.test,\"texto\noculto\",,")]
    [DataRow("Ejemplo,a@example.test,,a\tb,")]
    [DataRow("Ejemplo,a@example.test,,,\u200Bsi")]
    public void Rejects_formulas_and_controls_in_imported_fields(string line) =>
        Assert.ThrowsExactly<FormatException>(() => LeadIntake.Parse(Header + line, "Facebook"));

    [TestMethod]
    public void Field_limits_fail_without_truncation()
    {
        var fields = new[] { new string('a', 120), "uno@example.test", new string('b', 160), new string('c', 120), "Sí" };
        var valid = Header + string.Join(',', fields);
        Assert.HasCount(1, LeadIntake.Parse(valid, "Google Forms"));
        foreach (var i in new[] { 0, 1, 2, 3, 4 })
        {
            var invalid = (string[])fields.Clone();
            invalid[i] += new string('x', 255);
            var input = Header + string.Join(',', invalid);
            Assert.ThrowsExactly<FormatException>(() => LeadIntake.Parse(input, "Google Forms"));
        }
    }

    [TestMethod]
    public void Row_limit_excludes_header_and_counts_repeated_replies()
    {
        var input = "name,email\n" + string.Concat(Enumerable.Repeat("XYZ,a@example.test\n", 100));
        Assert.HasCount(100, LeadIntake.Parse(input, "Instagram"));
        Assert.ThrowsExactly<FormatException>(() => LeadIntake.Parse(input + "XYZ,a@example.test", "Instagram"));
    }

    [TestMethod]
    public void Character_limit_includes_unmapped_columns()
    {
        const string prefix = "name,email,metadata\nXYZ,a@example.test,";
        var input = prefix + new string('x', 65_536 - prefix.Length);
        Assert.HasCount(1, LeadIntake.Parse(input, "Facebook"));
        Assert.ThrowsExactly<FormatException>(() => LeadIntake.Parse(input + "x", "Facebook"));
    }
}
