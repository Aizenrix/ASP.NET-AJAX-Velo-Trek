namespace TaskFlowApi.Exceptions;

/// <summary>
/// Ресурс не найден.
/// </summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message)
    {
    }
}
