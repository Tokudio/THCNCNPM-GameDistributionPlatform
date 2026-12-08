namespace GameDistributionPlatform.WebApi.Exceptions;

public sealed class JwtUserLookupException : Exception
{
    public JwtUserLookupException(Exception cause)
        : base("An infrastructure error occurred while validating account information.")
    {
        FailureType = cause.GetBaseException().GetType().Name;
    }

    public string FailureType { get; }
}

