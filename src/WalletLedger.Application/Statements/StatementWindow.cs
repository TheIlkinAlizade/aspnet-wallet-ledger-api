using WalletLedger.Application.Exceptions;

namespace WalletLedger.Application.Statements;

public static class StatementWindow
{
    public const int DefaultDays = 31;
    public const int MaxDays = 366;

    public static (DateOnly Start, DateOnly End) Resolve(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var end = to ?? today;
        var start = from ?? DateOnly.FromDayNumber(Math.Max(end.DayNumber - (DefaultDays - 1), 0));

        if (start > end)
        {
            throw new RequestValidationException(["'from' must not be later than 'to'."]);
        }

        if (end.DayNumber - start.DayNumber + 1 > MaxDays)
        {
            throw new RequestValidationException([$"The date range cannot exceed {MaxDays} days."]);
        }

        return (start, end);
    }
}