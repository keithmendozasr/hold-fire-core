using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// The Claude API behind <see cref="IGraderClient"/>. SDK exceptions are logged by type and status only, since their
/// messages can carry the request.
/// </summary>
public sealed class AnthropicGraderClient(
    IAnthropicClient client,
    IOptions<GraderOptions> options,
    ILogger<AnthropicGraderClient> logger) : IGraderClient
{
    public string ModelId => options.Value.Model;

    /// <summary>
    /// The SDK's own retries are off, or calls would go out that the retry budget and the usage records never see. Its
    /// tracing is off because it can be set to record prompts.
    /// </summary>
    public static AnthropicClient CreateSdkClient(
        string apiKey,
        HttpClient httpClient) =>
        new()
        {
            ApiKey = apiKey,
            HttpClient = httpClient,
            MaxRetries = 0,
            OpenTelemetry = false,
        };

    public async Task<GraderReply> SendAsync(
        GraderRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return ToReply(await client.Messages.Create(ToParameters(request), cancellationToken));
        }
        catch (AnthropicRateLimitException)
        {
            return GraderReply.Failed(GraderStop.RateLimited);
        }
        catch (AnthropicApiException exception)
        {
            logger.LogWarning(
                "The model provider answered with an error: {ExceptionType}, status {StatusCode}.",
                exception.GetType().Name,
                (int)exception.StatusCode);

            return GraderReply.Failed(GraderStop.Unavailable);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Not only SDK exceptions: a body that is not JSON, such as a gateway's error page, surfaces as a JsonException.
            logger.LogWarning("The model provider could not be reached or understood: {ExceptionType}.", exception.GetType().Name);

            return GraderReply.Failed(GraderStop.Unavailable);
        }
    }

    private MessageCreateParams ToParameters(GraderRequest request) =>
        new()
        {
            Model = options.Value.Model,
            MaxTokens = options.Value.MaxTokens,
            System = new List<TextBlockParam>
            {
                new() { Text = request.Instructions, CacheControl = new CacheControlEphemeral() },
            },
            Messages =
            [
                new UserMessageParam
                {
                    Content = new List<ContentBlockParam>
                    {
                        new TextBlockParam { Text = request.ScenarioMessage, CacheControl = new CacheControlEphemeral() },
                    },
                },
                new UserMessageParam { Content = request.AnswerMessage },
            ],
            OutputConfig = new OutputConfig
            {
                Effort = options.Value.Effort,
                Format = new JsonOutputFormat
                {
                    Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(request.OutputSchema)!,
                },
            },
        };

    private static GraderReply ToReply(Message message)
    {
        var usage = new GraderUsage(
            message.Usage.InputTokens,
            message.Usage.OutputTokens,
            message.Usage.CacheReadInputTokens ?? 0,
            message.Usage.CacheCreationInputTokens ?? 0);
        var stop = message.StopReason?.Raw() switch
        {
            "end_turn" => GraderStop.Completed,
            "refusal" => GraderStop.Refused,
            _ => GraderStop.Incomplete,
        };

        // The last text block: an earlier one can hold an unfinished draft of the JSON.
        var text = message.Content
            .Select(block => block.Value)
            .OfType<TextBlock>()
            .LastOrDefault()?.Text;

        return new GraderReply(stop, text ?? "", usage);
    }
}
