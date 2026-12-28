using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.SignIn;
using HoldFire.Api.Infrastructure.ClientAddress;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>PRD 0002 T3 and T6: asking for a sign-in link. Each request takes the fixed answer time, so tests send theirs together.</summary>
[TestFixture]
public class LinkRequestTests
{
    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    private HttpClient anyone = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        factory = new HoldFireApiFactory();
        accounts = new TestAccounts(factory);
        anyone = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        anyone.Dispose();
        factory.Dispose();
    }

    private Task<HttpResponseMessage> AskAsync(string? email) => anyone.PostAsJsonAsync("/sign-in/links", new LinkRequest(email));

    private async Task<(HttpStatusCode Status, string Body, string Headers, TimeSpan Time)> ObserveAsync(string email)
    {
        var started = Stopwatch.GetTimestamp();

        using var response = await AskAsync(email);

        return (
            response.StatusCode,
            await response.Content.ReadAsStringAsync(),
            response.Headers.ToString() + response.Content.Headers,
            Stopwatch.GetElapsedTime(started));
    }
}
