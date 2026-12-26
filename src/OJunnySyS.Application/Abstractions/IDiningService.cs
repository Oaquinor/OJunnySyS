using OJunnySyS.Domain.Restaurant;

namespace OJunnySyS.Application.Abstractions;

public sealed record DiningProduct(Guid Id, string Name, string Sku, decimal Stock);
public sealed record DiningItem(Guid ProductId, decimal Quantity, PrepStation Station);
public sealed record DiningLine(DiningItem Item, string Name, decimal Price, decimal TaxRate, decimal Tax, decimal Total, bool Prepared = false, Guid? AddedBy = null, Guid? PaidSaleId = null, Guid? RecipeId = null);
public sealed record DiningTicket(DiningOrder Order, IReadOnlyList<DiningLine> Lines);
public sealed record DiningTender(Guid Id, string Name);
public sealed record DiningBoard(IReadOnlyList<DiningTender> Tenders, IReadOnlyList<DiningProduct> Products, IReadOnlyList<DiningTicket> Tickets, bool ShiftOpen);

public interface IDiningService
{
    Task<(IReadOnlyList<DiningProduct> Products, IReadOnlyList<DiningRecipe> Recipes)> RecipeCatalogAsync();
    Task SaveRecipeAsync(Guid dish, Guid? expected, IReadOnlyList<RecipePart> parts);
    Task<DiningBoard> GetDiningBoardAsync(string search);
    Task SendOrderAsync(int table, IReadOnlyList<DiningItem> items, Guid? existing = null, long revision = 0);
    Task MoveAsync(Guid id, long revision, int destination);
    Task PrepareAsync(Guid id, long revision, PrepStation station);
    Task PrepareLineAsync(Guid id, long revision, PrepStation station, int lineIndex);
    Task CancelOrderAsync(Guid id, long revision, string reason);
    Task<Guid> PayOrderAsync(Guid id, long revision, Guid idempotencyKey, decimal cashReceived, Guid? secondMethod = null, decimal secondAmount = 0, string? reference = null, IReadOnlyCollection<Guid>? products = null);
}
