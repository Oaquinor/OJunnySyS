using OJunnySyS.Domain.Common;
using OJunnySyS.Domain.Sales;

namespace OJunnySyS.Domain.Tests;

[TestClass]
public sealed class SalesInvoiceDraftTests
{
    [TestMethod]
    public void Draft_RejectsStaleUpdatesAndPreservesIssuedReference()
    {
        var draft = new SalesInvoiceDraft(Guid.NewGuid(), Guid.NewGuid(), " Pedido ", "{}");
        draft.Update("Pedido revisado", "{\"version\":1}", 0);
        Assert.ThrowsExactly<ConcurrencyConflictException>(() => draft.Update("Obsoleto", "{}", 0));
        Assert.AreEqual("Pedido revisado", draft.Title);
        var saleId = Guid.NewGuid();
        draft.MarkIssued(saleId, 1);
        Assert.AreEqual(saleId, draft.IssuedSaleId);
        Assert.ThrowsExactly<DomainException>(() => draft.Update("Cambiar emitido", "{}", 2));
        Assert.ThrowsExactly<DomainException>(() => draft.Cancel(2));
    }
    [TestMethod]
    public void CancelledDraft_CannotIssueAndInvalidContentDoesNotReplaceValidContent()
    {
        var draft = new SalesInvoiceDraft(Guid.NewGuid(), Guid.NewGuid(), "Pedido", "{}");
        Assert.ThrowsExactly<DomainException>(() => draft.Update("", "{}", 0));
        Assert.AreEqual("Pedido", draft.Title);
        Assert.AreEqual(0L, draft.Revision);
        draft.Cancel(0);
        Assert.ThrowsExactly<DomainException>(() => draft.MarkIssued(Guid.NewGuid(), 1));
        Assert.IsNull(draft.IssuedSaleId);
    }
}
