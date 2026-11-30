using Microsoft.VisualStudio.TestTools.UnitTesting;
using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class NcfSequenceTests
{
    [TestMethod]
    public void Issue_preserves_dgii_paper_ncf_shape_and_advances_only_one_folio()
    {
        var sequence = new NcfSequence(Guid.NewGuid(), " b02 ", 1, 2, new DateOnly(2027, 12, 31));

        Assert.AreEqual("B0200000001", sequence.Issue(new DateOnly(2026, 11, 30)));
        Assert.AreEqual("B0200000002", sequence.Issue(new DateOnly(2026, 11, 30)));
        Assert.AreEqual(0, sequence.Remaining);
        Assert.IsTrue(sequence.IsExhausted);
        Assert.Throws<DomainException>(() => sequence.Issue(new DateOnly(2026, 11, 30)));
    }

    [TestMethod]
    public void Rejects_unauthorized_types_invalid_ranges_and_expired_dates()
    {
        Assert.Throws<DomainException>(() => new NcfSequence(Guid.NewGuid(), "E32", 1, 10, new DateOnly(2027, 12, 31)));
        Assert.Throws<DomainException>(() => new NcfSequence(Guid.NewGuid(), "B02", 0, 10, new DateOnly(2027, 12, 31)));
        Assert.Throws<DomainException>(() => new NcfSequence(Guid.NewGuid(), "B02", 10, 9, new DateOnly(2027, 12, 31)));

        var validThrough = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var sequence = new NcfSequence(Guid.NewGuid(), "B01", 1, 10, validThrough);
        Assert.Throws<DomainException>(() => sequence.Issue(validThrough.AddDays(1)));
    }

    [TestMethod]
    public void Deactivated_sequence_cannot_issue_folios()
    {
        var sequence = new NcfSequence(Guid.NewGuid(), "B01", 1, 10, new DateOnly(2027, 12, 31));
        sequence.Deactivate();

        Assert.Throws<DomainException>(() => sequence.Issue(new DateOnly(2026, 11, 30)));
    }
}
