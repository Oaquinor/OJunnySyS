using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Cooperatives;
namespace OJunnySyS.Domain.Tests;
[TestClass]
public sealed class CooperativeLedgerTests
{
    private readonly Guid _tenant = Guid.NewGuid(), _creator = Guid.NewGuid(), _reviewer = Guid.NewGuid();
    private CooperativeAccount Account() => new(_tenant, Guid.NewGuid(), "AH-01", "DOP");
    private CooperativeMovement Movement(CooperativeAccount a, decimal amount = 100m, CooperativeMovementKind kind = CooperativeMovementKind.Deposit) =>
        new(_tenant, a.Id, Guid.NewGuid(), kind, amount, new DateOnly(2026, 12, 28), "Soporte de prueba", _creator);
    [TestMethod] public void New_account_has_zero_balance() => Assert.AreEqual(0m, Account().Balance);
    [TestMethod] public void Draft_does_not_change_balance() { var a = Account(); _ = Movement(a); Assert.AreEqual(0m, a.Balance); }
    [TestMethod] public void Other_reviewer_confirms_deposit_once()
    {
        var a = Account(); var m = Movement(a); a.Apply(m, _reviewer, 0, 0, DateTimeOffset.UtcNow);
        Assert.AreEqual(100m, a.Balance); Assert.AreEqual(CooperativeDocumentStatus.Confirmed, m.Status); Assert.AreEqual(_reviewer, m.ConfirmedBy);
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => a.Apply(m, _reviewer, 0, 0, DateTimeOffset.UtcNow)); Assert.AreEqual(100m, a.Balance);
    }
    [TestMethod] public void Author_cannot_confirm_own_movement()
    {
        var a = Account(); var m = Movement(a); Assert.ThrowsExactly<DomainException>(() => a.Apply(m, _creator, 0, 0, DateTimeOffset.UtcNow));
        Assert.AreEqual(0m, a.Balance); Assert.AreEqual(CooperativeDocumentStatus.Draft, m.Status);
    }
    [TestMethod] public void Withdrawal_cannot_overdraw_and_does_not_mutate_draft()
    {
        var a = Account(); var m = Movement(a, 1, CooperativeMovementKind.Withdrawal);
        Assert.ThrowsExactly<DomainException>(() => a.Apply(m, _reviewer, 0, 0, DateTimeOffset.UtcNow));
        Assert.AreEqual(0m, a.Balance); Assert.AreEqual(0L, m.Revision);
    }
    [TestMethod] public void Deposit_then_withdrawal_has_expected_balance()
    {
        var a = Account(); a.Apply(Movement(a), _reviewer, 0, 0, DateTimeOffset.UtcNow);
        a.Apply(Movement(a, 40, CooperativeMovementKind.Withdrawal), _reviewer, 1, 0, DateTimeOffset.UtcNow); Assert.AreEqual(60m, a.Balance);
    }
    [TestMethod] public void Stale_account_revision_cannot_spend_balance()
    {
        var a = Account(); a.Apply(Movement(a), _reviewer, 0, 0, DateTimeOffset.UtcNow); var m = Movement(a, 80, CooperativeMovementKind.Withdrawal);
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => a.Apply(m, _reviewer, 0, 0, DateTimeOffset.UtcNow)); Assert.AreEqual(100m, a.Balance);
    }
    [TestMethod] public void Cross_tenant_movement_is_rejected()
    {
        var a = Account(); var m = new CooperativeMovement(Guid.NewGuid(), a.Id, Guid.NewGuid(), CooperativeMovementKind.Deposit, 10, new DateOnly(2026, 12, 28), "Soporte", _creator);
        Assert.ThrowsExactly<DomainException>(() => a.Apply(m, _reviewer, 0, 0, DateTimeOffset.UtcNow)); Assert.AreEqual(0m, a.Balance);
    }
    [TestMethod] public void Other_account_movement_is_rejected()
    {
        var a = Account(); Assert.ThrowsExactly<DomainException>(() => a.Apply(Movement(Account()), _reviewer, 0, 0, DateTimeOffset.UtcNow));
    }
    [TestMethod] public void Cancelled_draft_cannot_be_confirmed()
    {
        var a = Account(); var m = Movement(a); m.Cancel(0); Assert.ThrowsExactly<DomainException>(() => a.Apply(m, _reviewer, 0, 1, DateTimeOffset.UtcNow)); Assert.AreEqual(0m, a.Balance);
    }
    [TestMethod] public void Confirmed_movement_cannot_be_cancelled()
    {
        var a = Account(); var m = Movement(a); a.Apply(m, _reviewer, 0, 0, DateTimeOffset.UtcNow); Assert.ThrowsExactly<DomainException>(() => m.Cancel(1));
    }
    [TestMethod] public void Invalid_amounts_are_not_rounded_silently()
    {
        foreach (var amount in new[] { 0m, -1m, 0.001m, 1000000000000m }) Assert.ThrowsExactly<DomainException>(() => Movement(Account(), amount));
    }
    [TestMethod] public void Currency_is_explicit_three_letter_code()
    {
        Assert.AreEqual("USD", new CooperativeAccount(_tenant, Guid.NewGuid(), "USD-1", "usd").Currency);
        foreach (var currency in new[] { "", "US", "123", "USDD" }) Assert.ThrowsExactly<DomainException>(() => new CooperativeAccount(_tenant, Guid.NewGuid(), "X", currency));
    }
    [TestMethod] public void Invalid_kind_and_empty_reference_are_rejected()
    {
        Assert.ThrowsExactly<DomainException>(() => Movement(Account(), 10, (CooperativeMovementKind)99));
        Assert.ThrowsExactly<DomainException>(() => new CooperativeMovement(_tenant, Guid.NewGuid(), Guid.NewGuid(), CooperativeMovementKind.Deposit, 10, new DateOnly(2026,12,28), " ", _creator));
    }
    [TestMethod] public void Loan_submission_is_only_a_request()
    {
        var loan = new CooperativeLoanRequest(_tenant, Guid.NewGuid(), Guid.NewGuid(), 1000, "DOP", "Solicitud de prueba", _creator);
        loan.Submit(0); Assert.AreEqual(CooperativeLoanStatus.Submitted, loan.Status); Assert.AreEqual(1000m, loan.Principal);
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => loan.Submit(0)); loan.Cancel(1); Assert.AreEqual(CooperativeLoanStatus.Cancelled, loan.Status);
    }
    [TestMethod] public void Missing_tenant_member_actor_and_request_are_rejected()
    {
        Assert.ThrowsExactly<DomainException>(() => new CooperativeAccount(Guid.Empty, Guid.NewGuid(), "X", "DOP"));
        Assert.ThrowsExactly<DomainException>(() => new CooperativeAccount(_tenant, Guid.Empty, "X", "DOP"));
        Assert.ThrowsExactly<DomainException>(() => new CooperativeLoanRequest(_tenant, Guid.NewGuid(), Guid.Empty, 1, "DOP", "X", _creator));
        Assert.ThrowsExactly<DomainException>(() => new CooperativeLoanRequest(_tenant, Guid.NewGuid(), Guid.NewGuid(), 1, "DOP", "X", Guid.Empty));
    }
    [TestMethod] public void Loan_review_requires_submission_distinct_actor_and_evidence()
    {
        var loan = new CooperativeLoanRequest(_tenant, Guid.NewGuid(), Guid.NewGuid(), 1000, "DOP", "Solicitud", _creator);
        var now = new DateTimeOffset(2026, 12, 29, 9, 30, 0, TimeSpan.FromHours(-4));
        Assert.ThrowsExactly<DomainException>(() => loan.Review(_reviewer, true, "Motivo", "E-1", 0, now));
        loan.Submit(0);
        Assert.ThrowsExactly<DomainException>(() => loan.Review(_creator, true, "Motivo", "E-1", 1, now));
        Assert.ThrowsExactly<DomainException>(() => loan.Review(Guid.Empty, true, "Motivo", "E-1", 1, now));
        Assert.ThrowsExactly<DomainException>(() => loan.Review(_reviewer, true, " ", "E-1", 1, now));
        Assert.ThrowsExactly<DomainException>(() => loan.Review(_reviewer, true, "Motivo", " ", 1, now));
        Assert.AreEqual(1L, loan.Revision); Assert.IsNull(loan.ReviewedBy);
        loan.Review(_reviewer, true, "  Revisado  ", "  E-1  ", 1, now);
        Assert.AreEqual(CooperativeLoanStatus.ReviewedFavorable, loan.Status);
        Assert.AreEqual(_reviewer, loan.ReviewedBy); Assert.AreEqual(now.ToUniversalTime(), loan.ReviewedAtUtc);
        Assert.AreEqual("Revisado", loan.ReviewReason); Assert.AreEqual("E-1", loan.ReviewEvidence);
        Assert.AreEqual(1000m, loan.Principal); Assert.AreEqual("DOP", loan.Currency);
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => loan.Review(_reviewer, false, "Otro", "E-2", 1, now));
        Assert.ThrowsExactly<DomainException>(() => loan.Review(_reviewer, false, "Otro", "E-2", 2, now));
        Assert.ThrowsExactly<DomainException>(() => loan.Cancel(2));
    }
    [TestMethod] public void Unfavorable_loan_review_is_terminal_without_financial_effect()
    {
        var loan = new CooperativeLoanRequest(_tenant, Guid.NewGuid(), Guid.NewGuid(), 500, "USD", "Solicitud", _creator);
        loan.Submit(0);
        loan.Review(_reviewer, false, "Falta respaldo", "E-2", 1, DateTimeOffset.UtcNow);
        Assert.AreEqual(CooperativeLoanStatus.ReviewedUnfavorable, loan.Status);
        Assert.AreEqual(500m, loan.Principal); Assert.AreEqual("USD", loan.Currency);
        Assert.ThrowsExactly<DomainException>(() => loan.Cancel(2));
        Assert.ThrowsExactly<DomainException>(() => loan.Submit(2));
    }
}
