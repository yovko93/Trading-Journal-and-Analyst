namespace TradingCoach.Application.Exceptions;

public sealed class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string entityName, Guid id)
        : base($"{entityName} '{id}' was not found.")
    {
    }
}
