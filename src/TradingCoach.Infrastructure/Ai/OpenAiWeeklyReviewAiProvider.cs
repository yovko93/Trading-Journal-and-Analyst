using OpenAI.Responses;
using Microsoft.Extensions.Configuration;
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Text.Json;
using TradingCoach.Application.Abstractions;
using TradingCoach.Application.Exceptions;
using TradingCoach.Application.Models;
using TradingCoach.Domain.Enums;

namespace TradingCoach.Infrastructure.Ai;

internal sealed class OpenAiWeeklyReviewAiProvider(
    IConfiguration configuration) : IWeeklyReviewAiProvider
{
    public async Task<WeeklyReviewAiProviderResult> AnalyzeAsync(
        WeeklyReviewAiProviderRequest request,
        CancellationToken cancellationToken)
    {
        var apiKey = configuration["OpenAI:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new WeeklyReviewAiProviderException(AiProviderFailureCategory.InvalidConfiguration,
                "OPENAI_API_KEY_MISSING", "The OpenAI provider is not configured.", false);

        var options = new ResponsesClientOptions
        {
            ProjectId = NullIfWhiteSpace(configuration["OpenAI:ProjectId"]),
            OrganizationId = NullIfWhiteSpace(configuration["OpenAI:OrganizationId"]),
        };
        options.AddPolicy(new ClientRequestIdPolicy(request.ClientRequestId), PipelinePosition.PerCall);
        var client = new ResponsesClient(new ApiKeyCredential(apiKey), options);
        var prompt = request.IsSemanticRepair
            ? $"{request.SystemPrompt}\n\n{request.Instructions}\n\nThis is the one permitted semantic repair. Correct only these validation defects and return the complete schema again:\n{JsonSerializer.Serialize(request.SemanticValidationErrors)}"
            : $"{request.SystemPrompt}\n\n{request.Instructions}";
        var input = $"BEGIN_{request.InputEnvelopeName}_JSON\n{request.StructuredInputJson}\nEND_{request.InputEnvelopeName}_JSON";
        var creation = new CreateResponseOptions
        {
            Model = request.Model,
            Instructions = prompt,
            StoredOutputEnabled = false,
            MaxOutputTokenCount = request.MaximumOutputTokens,
            ReasoningOptions = new()
            {
                ReasoningEffortLevel = new ResponseReasoningEffortLevel(request.ReasoningEffort),
            },
            TextOptions = new()
            {
                TextFormat = ResponseTextFormat.CreateJsonSchemaFormat(
                    request.OutputFormatName,
                    BinaryData.FromString(request.OutputSchemaJson),
                    request.OutputDescription,
                    jsonSchemaIsStrict: true),
            },
        };
        creation.InputItems.Add(ResponseItem.CreateUserMessageItem(input));

        try
        {
            var result = await client.CreateResponseAsync(creation, cancellationToken);
            var response = result.Value;
            var status = response.Status?.ToString() ?? "unknown";
            if (!string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase))
                throw MapIncomplete(response, result.GetRawResponse()?.Headers);
            var json = response.GetOutputText();
            if (string.IsNullOrWhiteSpace(json))
                throw new WeeklyReviewAiProviderException(AiProviderFailureCategory.StructuredOutputInvalid,
                    "OPENAI_EMPTY_STRUCTURED_OUTPUT", "The AI provider returned no structured review.", false,
                    RequestId(result.GetRawResponse()?.Headers));
            var usage = response.Usage;
            return new(
                "OpenAI",
                response.Id,
                RequestId(result.GetRawResponse()?.Headers),
                response.Model ?? request.Model,
                status,
                json,
                new(
                    usage?.InputTokenCount ?? 0,
                    usage?.OutputTokenCount ?? 0,
                    usage?.InputTokenDetails?.CachedTokenCount ?? 0,
                    usage?.OutputTokenDetails?.ReasoningTokenCount ?? 0),
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["serviceTier"] = response.ServiceTier?.ToString() ?? string.Empty,
                });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (WeeklyReviewAiProviderException)
        {
            throw;
        }
        catch (ClientResultException exception)
        {
            throw Map(exception);
        }
        catch (TimeoutException exception)
        {
            throw new WeeklyReviewAiProviderException(AiProviderFailureCategory.TimedOut,
                "OPENAI_TIMEOUT", "The AI provider timed out.", true, innerException: exception);
        }
        catch (HttpRequestException exception)
        {
            throw new WeeklyReviewAiProviderException(AiProviderFailureCategory.ProviderUnavailable,
                "OPENAI_NETWORK_FAILURE", "The AI provider is temporarily unavailable.", true, innerException: exception);
        }
    }

    internal static CreateResponseOptions CreateOptionsForContractTest(WeeklyReviewAiProviderRequest request)
    {
        var options = new CreateResponseOptions
        {
            Model = request.Model,
            Instructions = request.SystemPrompt + "\n\n" + request.Instructions,
            StoredOutputEnabled = false,
            MaxOutputTokenCount = request.MaximumOutputTokens,
            ReasoningOptions = new() { ReasoningEffortLevel = new(request.ReasoningEffort) },
            TextOptions = new()
            {
                TextFormat = ResponseTextFormat.CreateJsonSchemaFormat(request.OutputFormatName,
                    BinaryData.FromString(request.OutputSchemaJson), null, true),
            },
        };
        options.InputItems.Add(ResponseItem.CreateUserMessageItem(request.StructuredInputJson));
        return options;
    }

    private static WeeklyReviewAiProviderException MapIncomplete(ResponseResult response, PipelineResponseHeaders? headers)
    {
        var code = response.Error?.Code.ToString();
        var requestId = RequestId(headers);
        if (Contains(code, "insufficient_quota", "insufficient credits"))
            return new(AiProviderFailureCategory.InsufficientCredits, "OPENAI_INSUFFICIENT_CREDITS",
                "The AI provider account has insufficient credits.", false, requestId);
        if (Contains(code, "billing_hard_limit", "spend limit"))
            return new(AiProviderFailureCategory.SpendLimitReached, "OPENAI_SPEND_LIMIT_REACHED",
                "The AI provider account spend limit was reached.", false, requestId);
        return code?.Contains("rate", StringComparison.OrdinalIgnoreCase) == true
            ? new(AiProviderFailureCategory.RateLimited, "OPENAI_RATE_LIMITED", "The AI provider rate limit was reached.", true, requestId)
            : new(AiProviderFailureCategory.StructuredOutputInvalid, "OPENAI_RESPONSE_INCOMPLETE",
                "The AI provider did not complete the structured review.", false, requestId);
    }

    private static WeeklyReviewAiProviderException Map(ClientResultException exception)
    {
        if (exception.Status == 429 && Contains(exception.Message, "insufficient_quota", "insufficient credits"))
            return new(AiProviderFailureCategory.InsufficientCredits, "OPENAI_INSUFFICIENT_CREDITS",
                "The AI provider account has insufficient credits.", false, innerException: exception);
        if (exception.Status == 429 && Contains(exception.Message, "billing_hard_limit", "spend limit"))
            return new(AiProviderFailureCategory.SpendLimitReached, "OPENAI_SPEND_LIMIT_REACHED",
                "The AI provider account spend limit was reached.", false, innerException: exception);
        return exception.Status switch
        {
            401 or 403 => new(AiProviderFailureCategory.AuthenticationFailed, "OPENAI_AUTHENTICATION_FAILED",
                "The AI provider credentials or project access are invalid.", false, innerException: exception),
            408 => new(AiProviderFailureCategory.TimedOut, "OPENAI_TIMEOUT", "The AI provider timed out.", true, innerException: exception),
            429 => new(AiProviderFailureCategory.RateLimited, "OPENAI_RATE_LIMITED",
                "The AI provider rate limit or temporary quota was reached.", true, innerException: exception),
            >= 500 => new(AiProviderFailureCategory.ProviderUnavailable, "OPENAI_PROVIDER_UNAVAILABLE",
                "The AI provider is temporarily unavailable.", true, innerException: exception),
            400 => new(AiProviderFailureCategory.InvalidRequest, "OPENAI_INVALID_REQUEST",
                "The AI provider rejected the configured request.", false, innerException: exception),
            404 => new(AiProviderFailureCategory.ModelUnavailable, "OPENAI_MODEL_UNAVAILABLE",
                "The configured AI model is unavailable.", false, innerException: exception),
            _ => new(AiProviderFailureCategory.Unknown, "OPENAI_UNKNOWN_FAILURE",
                "The AI provider request failed.", false, innerException: exception),
        };
    }

    private static bool Contains(string? value, params string[] candidates) =>
        value is not null && candidates.Any(candidate => value.Contains(candidate, StringComparison.OrdinalIgnoreCase));

    private static string? RequestId(PipelineResponseHeaders? headers)
    {
        if (headers is null) return null;
        return headers.TryGetValue("x-request-id", out var requestId) ? requestId : null;
    }

    private static string? NullIfWhiteSpace(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private sealed class ClientRequestIdPolicy(string clientRequestId) : PipelinePolicy
    {
        public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            message.Request.Headers.Set("X-Client-Request-Id", clientRequestId);
            ProcessNext(message, pipeline, currentIndex);
        }

        public override async ValueTask ProcessAsync(PipelineMessage message,
            IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
        {
            message.Request.Headers.Set("X-Client-Request-Id", clientRequestId);
            await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
        }
    }
}
