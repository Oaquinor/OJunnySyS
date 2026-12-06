using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Features.CustomFields;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class CustomFieldTests
{
    [TestMethod]
    public void Definition_NormalizesLabelToStableAsciiCodeAndChoiceOptions()
    {
        var definition = new CustomFieldDefinition(Guid.NewGuid(), CustomFieldEntityType.Customer,
            "Nivel de interés", CustomFieldDataType.Choice, true, ["Calificado", "En seguimiento"]);

        Assert.AreEqual("nivel-de-interes", definition.Code);
        Assert.AreEqual("Nivel de interés", definition.Name);
        CollectionAssert.AreEqual(new[] { "Calificado", "En seguimiento" }, definition.Options.ToArray());
    }

    [TestMethod]
    public void ChoiceDefinition_RejectsDuplicateOrInsufficientOptions()
    {
        Assert.Throws<DomainException>(() => new CustomFieldDefinition(Guid.NewGuid(), CustomFieldEntityType.Product,
            "Color", CustomFieldDataType.Choice, false, ["Verde", " verde "]));
        Assert.Throws<DomainException>(() => new CustomFieldDefinition(Guid.NewGuid(), CustomFieldEntityType.Supplier,
            "Zona", CustomFieldDataType.Choice, false, ["Norte"]));
        Assert.Throws<DomainException>(() => new CustomFieldDefinition(Guid.NewGuid(), CustomFieldEntityType.Product,
            "Texto", CustomFieldDataType.Text, false, ["Una opción"]));
    }

    [TestMethod]
    public void Value_EnforcesLengthAndOptimisticRevision()
    {
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var value = new CustomFieldValue(tenantId, fieldId, CustomFieldEntityType.Customer,
            recordId, "  Inicial  ", actorId);

        Assert.AreEqual("Inicial", value.Value);
        value.Change("Actualizado", actorId, expectedRevision: 1);
        Assert.AreEqual(2, value.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => value.Change("Viejo", actorId, expectedRevision: 1));
        Assert.Throws<DomainException>(() => new CustomFieldValue(tenantId, fieldId,
            CustomFieldEntityType.Customer, recordId, new string('x', 2001), actorId));
    }

    [TestMethod]
    public void Definition_DeactivationPreservesHistoryAndUsesRevision()
    {
        var definition = new CustomFieldDefinition(Guid.NewGuid(), CustomFieldEntityType.Customer,
            "Segmento", CustomFieldDataType.Text, false);

        definition.SetActive(false, expectedRevision: 0);

        Assert.IsFalse(definition.IsActive);
        Assert.AreEqual(1, definition.Revision);
        Assert.Throws<ConcurrencyConflictException>(() => definition.SetActive(true, expectedRevision: 0));
    }
}
