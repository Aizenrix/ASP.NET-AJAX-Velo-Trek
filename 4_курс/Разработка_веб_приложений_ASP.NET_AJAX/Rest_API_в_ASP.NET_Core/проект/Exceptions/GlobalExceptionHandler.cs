using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TaskFlowApi.Exceptions;

namespace TaskFlowApi.Exceptions;

/// <summary>
/// Глобальный обработчик исключений (ProblemDetails без stack trace).
/// </summary>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);

        var (status, title, detail) = exception switch
        {
            NotFoundException nf => (
                StatusCodes.Status404NotFound,
                "Not Found",
                nf.Message),
            BusinessRuleException br => (
                StatusCodes.Status422UnprocessableEntity,
                "Business rule violation",
                br.Message),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "Внутренняя ошибка сервера")
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail
        };

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
