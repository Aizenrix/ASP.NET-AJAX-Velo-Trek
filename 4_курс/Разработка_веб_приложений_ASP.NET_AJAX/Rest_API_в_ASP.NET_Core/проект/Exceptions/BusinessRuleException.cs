namespace TaskFlowApi.Exceptions;

/// <summary>
/// Нарушение бизнес-правила.
/// </summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message)
    {
    }
}
