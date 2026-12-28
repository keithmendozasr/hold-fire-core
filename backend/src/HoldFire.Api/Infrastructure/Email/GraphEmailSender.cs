using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Infrastructure.Email;

/// <summary>
/// Sends through Microsoft 365 with plain HTTP calls (ADR 0006). Graph takes one body, so only the HTML is sent and
/// Exchange makes the plain-text part from it. Sending a finished MIME message would carry both, but Graph then always
/// keeps a copy in Sent Items, live link included.
/// </summary>
public sealed class GraphEmailSender(
    HttpClient http,
    IOptions<EmailOptions> options,
    TimeProvider timeProvider) : IEmailSender, IDisposable
{
    private static readonly TimeSpan TokenMargin = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim tokenLock = new(1, 1);

    private AccessToken? token;

    public async Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await PostMailAsync(message, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                token = null;
            }

            await ThrowIfRefusedAsync(response, "sendMail", cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            throw new EmailFailedException(exception.GetType().Name);
        }
    }

    public void Dispose() => tokenLock.Dispose();

    private async Task<HttpResponseMessage> PostMailAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        var from = Uri.EscapeDataString(options.Value.FromAddress);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://graph.microsoft.com/v1.0/users/{from}/sendMail")
        {
            Content = JsonContent.Create(new
            {
                message = new
                {
                    subject = message.Subject,
                    body = new { contentType = "HTML", content = message.Html },
                    toRecipients = new[] { new { emailAddress = new { address = message.To } } },
                },
                saveToSentItems = false,
            }),
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(cancellationToken));

        return await http.SendAsync(request, cancellationToken);
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        await tokenLock.WaitAsync(cancellationToken);

        try
        {
            var now = timeProvider.GetUtcNow();

            if (token is null || token.ExpiresAt - TokenMargin <= now)
            {
                token = await RequestTokenAsync(now, cancellationToken);
            }

            return token.Value;
        }
        finally
        {
            tokenLock.Release();
        }
    }

    private async Task<AccessToken> RequestTokenAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var graph = options.Value.Graph;
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = graph.ClientId,
            ["client_secret"] = graph.ClientSecret,
            ["scope"] = "https://graph.microsoft.com/.default",
        });
        var tenant = Uri.EscapeDataString(graph.TenantId);
        using var response = await http.PostAsync(
            $"https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token",
            content,
            cancellationToken);

        await ThrowIfRefusedAsync(response, "token", cancellationToken);

        var reply = await response.Content.ReadFromJsonAsync<TokenReply>(cancellationToken)
            ?? throw new EmailFailedException("token empty");

        return new AccessToken(reply.AccessToken, now.AddSeconds(reply.ExpiresIn));
    }

    /// <summary>Only the provider's error code goes on: its message can quote the address.</summary>
    private static async Task ThrowIfRefusedAsync(
        HttpResponseMessage response,
        string call,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw new EmailFailedException($"{call} {(int)response.StatusCode} {await ReadErrorCodeAsync(response, cancellationToken)}".TrimEnd());
    }

    /// <summary>Graph answers with an error object; the token endpoint answers with the code itself.</summary>
    private static async Task<string?> ReadErrorCodeAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));

            if (body.RootElement.ValueKind != JsonValueKind.Object || !body.RootElement.TryGetProperty("error", out var error))
            {
                return null;
            }

            return error.ValueKind switch
            {
                JsonValueKind.String => error.GetString(),
                JsonValueKind.Object when error.TryGetProperty("code", out var code) => code.ToString(),
                _ => null,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record AccessToken(
        string Value,
        DateTimeOffset ExpiresAt);

    private sealed record TokenReply(
        [property: JsonPropertyName("access_token"), JsonRequired] string AccessToken,
        [property: JsonPropertyName("expires_in"), JsonRequired] int ExpiresIn);
}
