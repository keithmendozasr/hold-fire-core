using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HoldFire.Api.Features.DevSignIn;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// A trainee signed in through the dev-only sign-in. It keeps its session cookie itself and ignores later
/// Set-Cookie headers, so it goes on sending the cookie after sign-out, as a replayed copy would.
/// </summary>
public sealed class TraineeClient : IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly HttpClient http;

    private string cookie = "";

    private TraineeClient(HttpClient http) => this.http = http;

    public Guid AccountId { get; private set; }

    public static async Task<TraineeClient> SignInAsync(
        HoldFireApiFactory factory,
        Guid? accountId = null)
    {
        var client = new TraineeClient(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));

        using var response = await client.http.PostAsJsonAsync("/dev/sign-in", new DevSignInRequest(accountId));

        response.EnsureSuccessStatusCode();

        var cookiePrefix = $"{AuthenticationExtensions.CookieName}=";

        client.cookie = response.Headers
            .GetValues("Set-Cookie")
            .Single(header => header.StartsWith(cookiePrefix, StringComparison.Ordinal))
            .Split(';')[0];
        client.AccountId = (await response.Content.ReadFromJsonAsync<DevSignInResponse>())!.AccountId;

        return client;
    }

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(new HttpRequestMessage(HttpMethod.Get, path));

    public Task<HttpResponseMessage> PostAsync(
        string path,
        object? body = null,
        CancellationToken cancellationToken = default) =>
        SendAsync(
            new HttpRequestMessage(HttpMethod.Post, path) { Content = body is null ? null : JsonContent.Create(body, options: Json) },
            cancellationToken);

    public void Dispose() => http.Dispose();

    private Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken = default)
    {
        request.Headers.Add("Cookie", cookie);

        return http.SendAsync(request, cancellationToken);
    }
}
