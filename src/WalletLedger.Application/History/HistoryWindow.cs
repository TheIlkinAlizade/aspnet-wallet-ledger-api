using WalletLedger.Application.Exceptions;

namespace WalletLedger.Application.History;

public static class HistoryWindow
{
    public static readonly TimeSpan DefaultSpan = TimeSpan.FromDays(30);
    public static readonly TimeSpan MaxSpan = TimeSpan.FromDays(366);

    public static (DateTimeOffset From, DateTimeOffset To) Resolve(
        DateTimeOffset? from, DateTimeOffset? to, DateTimeOffset now)
    {
        var end = to ?? now;
        var start = from ?? end - DefaultSpan;

        if (start >= end)
        {
            throw new RequestValidationException(["'from' must be earlier than 'to'."]);
        }

        if (end - start > MaxSpan)
        {
            throw new RequestValidationException(
                [$"The date range cannot exceed {MaxSpan.TotalDays} days."]);
        }

        return (start.ToUniversalTime(), end.ToUniversalTime());
    }
}