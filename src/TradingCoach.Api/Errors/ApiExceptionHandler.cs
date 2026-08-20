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
            UnauthenticatedUserException => (
                StatusCodes.Status401Unauthorized,
                "Authentication required",
                "An authenticated user is required for this operation."),
            DuplicateImportFileException => (
                StatusCodes.Status409Conflict,
                "Duplicate import file",
                exception.Message),
            TradeConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Trade concurrency conflict",
                exception.Message),
            WeeklyReviewAiRequestException ai when ai.Kind == WeeklyReviewAiRequestErrorKind.ServiceUnavailable => (
                StatusCodes.Status503ServiceUnavailable,
                "Weekly AI review unavailable",
                exception.Message),
            WeeklyReviewAiRequestException ai when ai.Kind == WeeklyReviewAiRequestErrorKind.Conflict => (
                StatusCodes.Status409Conflict,
                "Weekly AI review conflict",
                exception.Message),
            WeeklyReviewAiRequestException => (
                StatusCodes.Status400BadRequest,
                "Weekly AI review validation failed",
                exception.Message),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Trade concurrency conflict",
                "The trade was changed by another request. Reload it and retry."),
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
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
        };
        if (exception is DuplicateImportFileException duplicateImport)
        {
            problem.Extensions["existingImportBatchId"] = duplicateImport.ExistingImportBatchId;
        }
        if (exception is TradeConcurrencyException or DbUpdateConcurrencyException)
        {
            problem.Extensions["code"] = "TRADE_CONCURRENCY_CONFLICT";
        }
        if (exception is WeeklyReviewAiRequestException aiException)
        {
            problem.Extensions["code"] = aiException.ErrorCode;
        }

        await httpContext.Response.WriteAsJsonAsync(
            problem,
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
