using Microsoft.Data.SqlClient;

namespace GameDistributionPlatform.Deployment.Demo;

internal static class DemoConnection
{
    public const string Database = "GameDistributionPlatform_Demo";
    public const string Server = "lpc:LAPTOP-UI1V2NBG";

    public static string Validate(string? configured)
    {
        const string error = "ConnectionStrings__LocalDemo must explicitly use the approved local instance and Demo catalog, with encrypted Windows Authentication.";
        if (string.IsNullOrWhiteSpace(configured))
            throw new DemoPreparationException(error);

        SqlConnectionStringBuilder input;
        try
        {
            input = new SqlConnectionStringBuilder(configured);
        }
        catch (ArgumentException)
        {
            throw new DemoPreparationException(error);
        }

        if (input.InitialCatalog != Database || !input.DataSource.Equals(Server, StringComparison.OrdinalIgnoreCase) ||
            !input.IntegratedSecurity || input.Encrypt != SqlConnectionEncryptOption.Mandatory ||
            input.UserID.Length != 0 || input.Password.Length != 0 || input.AttachDBFilename.Length != 0 ||
            input.FailoverPartner.Length != 0 || input.Authentication != SqlAuthenticationMethod.NotSpecified)
            throw new DemoPreparationException(error);

        return new SqlConnectionStringBuilder
        {
            DataSource = Server,
            InitialCatalog = Database,
            IntegratedSecurity = true,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = input.TrustServerCertificate,
            ConnectTimeout = 5,
            ConnectRetryCount = 0
        }.ConnectionString;
    }
}

internal sealed class DemoPreparationException(string message) : Exception(message);
