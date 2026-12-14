using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.SqlServer;

internal sealed class WalletSandboxApiFactAttribute : FactAttribute
{
    public const string Authorization = "GDP_WALLET_GATE_E";
    public const string RunVariable = "GDP_WALLET_GATE_E_RUN_ID";

    public WalletSandboxApiFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Authorization) != "1")
            Skip = $"NOT RUN. Set {Authorization}=1 and supply {RunVariable}.";
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WalletSandboxApiCollection : ICollectionFixture<WalletSandboxApiFixture>
{
    public const string Name = "Wallet Sandbox HTTP";
}

public sealed class WalletSandboxApiFixture : SqlServerWalletFixture
{
    protected override string FixtureTag => "we";
    protected override string GateName => "Gate E";
    protected override string AuthorizationVariable => WalletSandboxApiFactAttribute.Authorization;
    protected override string RunVariable => WalletSandboxApiFactAttribute.RunVariable;
    protected override string[] RetainedFixtureTags => ["wd", "we"];
    internal override WalletSqlHostProfile MainProfile => new(RefreshIdentity: true);
}
