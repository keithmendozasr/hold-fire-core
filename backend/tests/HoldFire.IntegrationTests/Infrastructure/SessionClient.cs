using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HoldFire.Api.Features.DevSignIn;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// A signed-in user. It keeps its session cookie itself and ignores later Set-Cookie headers, so it goes on sending the
/// cookie after sign-out, as a replayed copy would.
/// </summary>
public sealed class SessionClient : IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly HttpClient http;

    private readonly string cookie;

    private SessionClient(
        HttpClient http,
        string cookie,
        Guid accountId)
    {
        this.http = http;
        this.cookie = cookie;
        AccountId = accountId;
    }

    public Guid AccountId { get; }

    /// <summary>The dev-only sign-in.</summary>
    public static async Task<SessionClient> SignInAsync(
        HoldFireApiFactory factory,
        Guid? accountId = null)
    {
        using var http = CreateHttpClient(factory);
        using var response = await http.PostAsJsonAsync("/dev/sign-in", new DevSignInRequest(accountId));

        response.EnsureSuccessStatusCode();

        return FromSignIn(factory, response, (await response.Content.ReadFromJsonAsync<DevSignInResponse>())!.AccountId);
    }

    /// <summary>Carries on with the session that a sign-in response started.</summary>
    public static SessionClient FromSignIn(
        HoldFireApiFactory factory,
        HttpResponseMessage response,
        Guid accountId)
    {
        var cookiePrefix = $"{AuthenticationExtensions.CookieName}=";
        var cookie = response.Headers
            .GetValues("Set-Cookie")
            .Single(header => header.StartsWith(cookiePrefix, StringComparison.Ordinal))
            .Split(';')[0];

        return new SessionClient(CreateHttpClient(factory), cookie, accountId);
    }

    public Task<HttpResponseMessage> GetAsync(string path) => SendAsync(new HttpRequestMessage(HttpMethod.Get, path));

    public Task<HttpResponseMessage> PostAsync(
        string path,
        object? body = null,
        CancellationToken cancellationToken = default) =>
        SendAsync(
            new HttpRequestMessage(HttpMethod.Post, path) { Content = body is null ? null : JsonContent.Create(body, options: Json) },
            cancellationToken);

    public Task<HttpResponseMessage> DeleteAsync(string path) => SendAsync(new HttpRequestMessage(HttpMethod.Delete, path));

    /// <summary>A POST has an empty JSON body, for tests that only ask whether the call is let in.</summary>
    public Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path) =>
        method == HttpMethod.Post
            ? PostAsync(path, new { })
            : SendAsync(new HttpRequestMessage(method, path));

    public void Dispose() => http.Dispose();

    private static HttpClient CreateHttpClient(HoldFireApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken = default)
    {
        request.Headers.Add("Cookie", cookie);

        return http.SendAsync(request, cancellationToken);
    }
}
