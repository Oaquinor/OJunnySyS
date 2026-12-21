namespace OJunnySyS.Application.Abstractions;

public interface IReplenishmentSettings
{
    Task<decimal?> GetAsync(Guid warehouse, Guid product);
    Task SaveAsync(Guid warehouse, Guid product, decimal? expected, decimal? minimum);
}
