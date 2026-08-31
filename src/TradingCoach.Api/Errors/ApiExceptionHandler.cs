using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Services;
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
            IctMarketAiRequestException ai when ai.Kind == IctMarketAiRequestErrorKind.NotFound => (
                StatusCodes.Status404NotFound, "ICT AI market analysis not found", exception.Message),
            IctMarketAiRequestException ai when ai.Kind == IctMarketAiRequestErrorKind.Conflict => (
                StatusCodes.Status409Conflict, "ICT AI market analysis conflict", exception.Message),
            IctMarketAiRequestException ai when ai.Kind == IctMarketAiRequestErrorKind.ServiceUnavailable => (
                StatusCodes.Status503ServiceUnavailable, "ICT AI market analysis unavailable", exception.Message),
            IctMarketAiRequestException => (
                StatusCodes.Status400BadRequest, "ICT AI market analysis validation failed", exception.Message),
            MarketDataException market when market.Kind == MarketDataErrorKind.NotFound => (
                StatusCodes.Status404NotFound, "Market data not found", exception.Message),
            MarketDataException market when market.Kind == MarketDataErrorKind.Conflict => (
                StatusCodes.Status409Conflict, "Market data conflict", exception.Message),
            MarketDataException market when market.Kind is MarketDataErrorKind.ServiceUnavailable
                or MarketDataErrorKind.TransientProvider => (
                StatusCodes.Status503ServiceUnavailable, "Market data unavailable", exception.Message),
            MarketDataException market when market.Kind == MarketDataErrorKind.Authentication => (
                StatusCodes.Status503ServiceUnavailable, "Market data provider unavailable", exception.Message),
            MarketDataException => (
                StatusCodes.Status400BadRequest, "Market data validation failed", exception.Message),
            LiveMarketDataException liveMarket when liveMarket.Reconnectable => (
                StatusCodes.Status503ServiceUnavailable, "Live market data unavailable", exception.Message),
            LiveMarketDataException => (
                StatusCodes.Status400BadRequest, "Live market data validation failed", exception.Message),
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

        if (exception is MarketDataException marketFailure)
        {
            // Provider exceptions may carry transport details in their inner exception.
            // Keep API logs operationally useful without logging provider payloads or credentials.
            LogMarketDataRequestFailure(logger, status, marketFailure.ErrorCode);
        }
        else if (exception is LiveMarketDataException liveFailure)
        {
            LogMarketDataRequestFailure(logger, status, liveFailure.ErrorCode);
        }
        else if (status >= StatusCodes.Status500InternalServerError)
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
        if (exception is IctMarketAiRequestException marketAiException)
        {
            problem.Extensions["code"] = marketAiException.ErrorCode;
        }
        if (exception is MarketDataException marketDataException)
        {
            problem.Extensions["code"] = marketDataException.ErrorCode;
        }
        if (exception is LiveMarketDataException liveMarketDataException)
        {
            problem.Extensions["code"] = liveMarketDataException.ErrorCode;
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

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Market-data request failed with status code {StatusCode} and code {ErrorCode}; provider details were not logged")]
    private static partial void LogMarketDataRequestFailure(ILogger logger, int statusCode, string errorCode);
}
