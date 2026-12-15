namespace GameDistributionPlatform.Application.Exceptions;

public sealed class ReviewException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
