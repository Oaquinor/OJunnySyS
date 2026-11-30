using OJunnySyS.Domain.Accounting;

namespace OJunnySyS.Application.Contracts;

public sealed record ChartAccountDto(Guid Id, string Code, string Name, AccountType Type, string? Description, bool IsSystem, bool IsActive,
    long Revision, decimal DebitBalance, decimal CreditBalance);
public sealed record CostCenterDto(Guid Id, string Code, string Name, string? Description, bool IsActive, long Revision);
public sealed record CreateCostCenterRequest(string Code, string Name, string? Description = null);
public sealed record UpdateCostCenterRequest(string Name, string? Description, long ExpectedRevision);
public sealed record SetCostCenterActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record CreateChartAccountRequest(string Code, string Name, AccountType Type, string? Description = null);
public sealed record SetChartAccountActiveRequest(bool IsActive, long ExpectedRevision);
public sealed record JournalEntryLineRequest(Guid AccountId, decimal Debit, decimal Credit, string? Memo = null);
public sealed record CreateJournalEntryRequest(DateOnly EntryDate, string Description, IReadOnlyCollection<JournalEntryLineRequest> Lines);
public sealed record JournalEntryLineDto(Guid AccountId, string AccountCode, string AccountName, decimal Debit, decimal Credit, string? Memo, Guid? CostCenterId = null, string? CostCenterCode = null, string? CostCenterName = null);
public sealed record JournalEntryDto(Guid Id, string Number, DateOnly EntryDate, string Description, JournalEntryStatus Status,
    decimal TotalDebit, decimal TotalCredit, DateTimeOffset CreatedAtUtc, IReadOnlyList<JournalEntryLineDto> Lines);
public sealed record TrialBalanceLineDto(Guid AccountId, string Code, string Name, AccountType Type, decimal Debit, decimal Credit);
public sealed record TrialBalanceDto(DateOnly AsOfDate, IReadOnlyList<TrialBalanceLineDto> Lines, decimal TotalDebit, decimal TotalCredit);
public sealed record FinancialStatementLineDto(string Code, string Name, AccountType Type, decimal Amount);
public sealed record ProfitAndLossDto(DateOnly From, DateOnly To, IReadOnlyList<FinancialStatementLineDto> Revenue,
    IReadOnlyList<FinancialStatementLineDto> Expenses, decimal TotalRevenue, decimal TotalExpenses, decimal NetIncome);
public sealed record FinancialPositionDto(DateOnly AsOfDate, IReadOnlyList<FinancialStatementLineDto> Assets,
    IReadOnlyList<FinancialStatementLineDto> Liabilities, IReadOnlyList<FinancialStatementLineDto> Equity,
    decimal TotalAssets, decimal TotalLiabilities, decimal TotalEquity, decimal CurrentAndAccumulatedResult);
public sealed record CashFlowAccountDto(string Code, string Name, decimal OpeningBalance, decimal Inflows, decimal Outflows, decimal ClosingBalance);
public sealed record CashFlowDayDto(DateOnly Date, decimal Inflows, decimal Outflows, decimal ClosingBalance);
public sealed record CashFlowDto(DateOnly From, DateOnly To, decimal OpeningBalance, decimal TotalInflows, decimal TotalOutflows,
    decimal ClosingBalance, IReadOnlyList<CashFlowAccountDto> Accounts, IReadOnlyList<CashFlowDayDto> Days);
public sealed record CostCenterSalesSummaryDto(Guid? CostCenterId, string Code, string Name, int SalesCount,
    decimal Revenue, decimal CostOfGoods, decimal GrossProfit);
public sealed record CostCenterSalesReportDto(DateOnly From, DateOnly To, IReadOnlyList<CostCenterSalesSummaryDto> Centers,
    decimal TotalRevenue, decimal TotalCostOfGoods, decimal GrossProfit);
