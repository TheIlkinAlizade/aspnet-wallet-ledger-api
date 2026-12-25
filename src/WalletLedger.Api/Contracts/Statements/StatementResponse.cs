using WalletLedger.Application.Statements;

namespace WalletLedger.Api.Contracts.Statements;

public sealed record StatementResponse(
    Guid AccountId,
    DateOnly Day,
    string Currency,
    long OpeningMinorUnits,
    string Opening,
    long CreditsMinorUnits,
    string Credits,
    long DebitsMinorUnits,
    string Debits,
    long ClosingMinorUnits,
    string Closing,
    int EntryCount,
    DateTimeOffset GeneratedAt)
{
    public static StatementResponse From(StatementView view) => new(
        view.AccountId,
        view.Day,
        view.Closing.Currency.Code,
        view.Opening.MinorUnits,
        view.Opening.ToAmountString(),
        view.Credits.MinorUnits,
        view.Credits.ToAmountString(),
        view.Debits.MinorUnits,
        view.Debits.ToAmountString(),
        view.Closing.MinorUnits,
        view.Closing.ToAmountString(),
        view.EntryCount,
        view.GeneratedAt);
}

public sealed record StatementListResponse(IReadOnlyList<StatementResponse> Items, DateOnly? NextCursor)
{
    public static StatementListResponse From(StatementPage page) =>
        new(page.Items.Select(StatementResponse.From).ToList(), page.NextCursor);
}