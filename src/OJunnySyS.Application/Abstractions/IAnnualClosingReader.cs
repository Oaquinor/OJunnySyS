using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Abstractions;

public sealed record ClosingBalance(Guid Id, string Code, string Name, AccountType Type, bool Active,
    decimal Debit, decimal Credit);
public sealed record AnnualLedger(int Year, string Currency, DateOnly Today, IReadOnlyList<int> ClosedMonths,
    IReadOnlyList<ClosingBalance> Accounts, decimal JournalDebit, decimal JournalCredit, string CompanyName = "");
public interface IAnnualClosingReader
{
    Task<AnnualLedger> ReadYearAsync(int year);
}
