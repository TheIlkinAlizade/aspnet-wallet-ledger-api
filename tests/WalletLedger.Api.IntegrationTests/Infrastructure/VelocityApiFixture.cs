using System.Globalization;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class VelocityApiFixture : ApiFixture
{
    public const int MaxTransfers = 3;
    public const long MaxTotalMinorUnits = 10_000;

    protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["Velocity:MaxTransfers"] = MaxTransfers.ToString(CultureInfo.InvariantCulture),
        ["Velocity:WindowMinutes"] = "10",
        ["Velocity:MaxTotalMinorUnits:AZN"] = MaxTotalMinorUnits.ToString(CultureInfo.InvariantCulture),
        ["Velocity:MaxTotalMinorUnits:USD"] = MaxTotalMinorUnits.ToString(CultureInfo.InvariantCulture),
        ["Velocity:MaxTotalMinorUnits:EUR"] = MaxTotalMinorUnits.ToString(CultureInfo.InvariantCulture)
    };
}