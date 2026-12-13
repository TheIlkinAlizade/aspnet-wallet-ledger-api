using System.ComponentModel.DataAnnotations;
using WalletLedger.Domain;

namespace WalletLedger.Infrastructure.Velocity;

public sealed class VelocityOptions : IValidatableObject
{
    public const string SectionName = "Velocity";

    private static readonly string[] RequiredCurrencyCodes =
        [Currency.Azn.Code, Currency.Usd.Code, Currency.Eur.Code];

    [Range(1, 1000)]
    public int MaxTransfers { get; init; } = 5;

    [Range(1, 1440)]
    public int WindowMinutes { get; init; } = 10;

    public Dictionary<string, long> MaxTotalMinorUnits { get; init; } = new()
    {
        [Currency.Azn.Code] = 500_000,
        [Currency.Usd.Code] = 300_000,
        [Currency.Eur.Code] = 300_000
    };

    public VelocityPolicy PolicyFor(Currency currency)
    {
        var limit = MaxTotalMinorUnits[currency.Code];
        return new VelocityPolicy(currency, MaxTransfers, TimeSpan.FromMinutes(WindowMinutes), limit);
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var code in RequiredCurrencyCodes)
        {
            if (!MaxTotalMinorUnits.TryGetValue(code, out var limit) || limit < 1 || limit > Money.MaxMinorUnits)
            {
                yield return new ValidationResult(
                    $"A total limit between 1 and {Money.MaxMinorUnits} is required for {code}.",
                    [nameof(MaxTotalMinorUnits)]);
            }
        }
    }
}