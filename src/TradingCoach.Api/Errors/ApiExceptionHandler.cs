using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Application.Exceptions;
using TradingCoach.Domain.Exceptions;

namespace TradingCoach.Api.Errors;

internal sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            DomainValidationException => (
                StatusCodes.Status400BadRequest,
                "Domain validation failed",
                exception.Message),
            EntityNotFoundException => (
                StatusCodes.Status404NotFound,
                "Resource not found",
                exception.Message),
            DbUpdateException => (
                StatusCodes.Status409Conflict,
                "Persistence conflict",
                "The operation conflicts with an existing record or database constraint."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Unexpected error",
                "An unexpected error occurred."),
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandledError(logger, exception);
        }
        else
        {
            LogRequestFailure(logger, status, exception);
        }

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path,
            },
            cancellationToken);

        return true;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Unhandled API error")]
    private static partial void LogUnhandledError(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Request failed with status code {StatusCode}")]
    private static partial void LogRequestFailure(ILogger logger, int statusCode, Exception exception);
}
