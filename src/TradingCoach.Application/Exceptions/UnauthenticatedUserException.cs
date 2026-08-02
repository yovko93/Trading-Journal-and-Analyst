namespace TradingCoach.Application.Exceptions;

public sealed class UnauthenticatedUserException : Exception
{
    public UnauthenticatedUserException()
        : base("An authenticated user is required for this operation.")
    {
    }
}
