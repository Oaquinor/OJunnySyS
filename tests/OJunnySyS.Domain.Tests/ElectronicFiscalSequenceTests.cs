using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Fiscal;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class ElectronicFiscalSequenceTests
{
    [TestMethod]
    public void Issues_ten_digit_e_ncf_and_advances_only_authorized_range()
    {
        var sequence = new ElectronicFiscalSequence(Guid.NewGuid(), "31", 8, 9, new DateOnly(2028, 12, 31));
        Assert.AreEqual("E310000000008", sequence.Issue(new DateOnly(2026, 12, 2)));
        Assert.AreEqual("E310000000009", sequence.Issue(new DateOnly(2026, 12, 2)));
        Assert.AreEqual(0, sequence.Remaining);
        Assert.IsTrue(sequence.IsExhausted);
        Assert.Throws<DomainException>(() => sequence.Issue(new DateOnly(2026, 12, 2)));
    }

    [TestMethod]
    public void Rejects_paper_ncf_types_bad_bounds_and_expired_ranges()
    {
        Assert.Throws<DomainException>(() => new ElectronicFiscalSequence(Guid.NewGuid(), "B01", 1, 10, new DateOnly(2028, 12, 31)));
        Assert.Throws<DomainException>(() => new ElectronicFiscalSequence(Guid.NewGuid(), "42", 1, 10, new DateOnly(2028, 12, 31)));
        Assert.Throws<DomainException>(() => new ElectronicFiscalSequence(Guid.NewGuid(), "31", 0, 10, new DateOnly(2028, 12, 31)));
        Assert.Throws<DomainException>(() => new ElectronicFiscalSequence(Guid.NewGuid(), "31", 10, 9, new DateOnly(2028, 12, 31)));
        Assert.Throws<DomainException>(() => new ElectronicFiscalSequence(Guid.NewGuid(), "31", 1, 10, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1)));
    }

    [TestMethod]
    public void Deactivation_prevents_issue_without_releasing_the_remaining_folios()
    {
        var sequence = new ElectronicFiscalSequence(Guid.NewGuid(), "32", 1, 10, new DateOnly(2028, 12, 31));
        sequence.Issue(new DateOnly(2026, 12, 2));
        var remaining = sequence.Remaining;
        sequence.Deactivate();

        Assert.AreEqual(remaining, sequence.Remaining);
        Assert.Throws<DomainException>(() => sequence.Issue(new DateOnly(2026, 12, 2)));
    }
}
