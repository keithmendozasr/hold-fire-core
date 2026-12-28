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

    [Test]
    public async Task ATraineeIsSentALinkThatSignsThemIn()
    {
        var account = await accounts.CreateAsync();

        using var asked = await AskAsync($" {account.Email!.ToUpperInvariant()} ");

        var message = factory.Email.To(account.Email).Single();

        using var response = await anyone.PostAsJsonAsync("/sign-in/link", new LinkSignInRequest(factory.Email.LastTokenTo(account.Email)));

        Assert.That(message.Kind, Is.EqualTo(EmailKind.SignInLink));
        Assert.That(message.Text, Does.Contain("https://app.holdfire.app/sign-in#"));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ATraineeWhoseInvitationExpiredIsSentANewOne()
    {
        var account = await accounts.CreateAsync(setUp: false);

        using var asked = await AskAsync(account.Email);

        var message = factory.Email.To(account.Email!).Single();

        Assert.That(message.Kind, Is.EqualTo(EmailKind.Invitation));
        Assert.That(message.Text, Does.Contain("https://app.holdfire.app/invitation#"));
    }

    [TestCase(AccountRole.Admin)]
    [TestCase(AccountRole.SuperAdmin)]
    public async Task AnAdminIsToldToUseTheirPasskeyAndNeverGetsALink(AccountRole role)
    {
        var admin = await accounts.CreateAsync(role);
        var responses = await Task.WhenAll(AskAsync(admin.Email), AskAsync(admin.Email));

        await using var database = PostgresDatabase.CreateContext();

        var message = factory.Email.To(admin.Email!).Single();

        Assert.That(responses.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Accepted));
        Assert.That(message.Kind, Is.EqualTo(EmailKind.UseYourPasskey));
        Assert.That(message.Text, Does.Not.Contain("http"));
        Assert.That(database.AccountLinks.Any(link => link.AccountId == admin.Id), Is.False);
    }

    [Test]
    public async Task TheAnswerDoesNotSayWhetherTheAddressHasAnAccount()
    {
        var known = await accounts.CreateAsync();
        var disabled = await accounts.CreateAsync(status: AccountStatus.Disabled);
        var admin = await accounts.CreateAsync(AccountRole.Admin);
        var answers = await Task.WhenAll(
            ObserveAsync(known.Email!),
            ObserveAsync(disabled.Email!),
            ObserveAsync(admin.Email!),
            ObserveAsync($"nobody-{Guid.NewGuid():N}@example.com"),
            ObserveAsync("not an address"));

        Assert.That(answers.Select(answer => (answer.Status, answer.Body, answer.Headers)).Distinct().Count(), Is.EqualTo(1));
        Assert.That(answers.Select(answer => answer.Time), Is.All.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(990)));
        Assert.That(factory.Email.To(disabled.Email!), Is.Empty);
    }

    [Test]
    public async Task OneAccountIsSentAtMostFiveLinksAnHour()
    {
        var account = await accounts.CreateAsync();
        var asked = await Task.WhenAll(Enumerable.Range(0, 7).Select(_ => AskAsync(account.Email)));

        Assert.That(asked.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Accepted));
        Assert.That(factory.Email.To(account.Email!), Has.Count.EqualTo(5));

        factory.Clock.Advance(TimeSpan.FromHours(1));

        using var later = await AskAsync(account.Email);

        Assert.That(factory.Email.To(account.Email!), Has.Count.EqualTo(6));
    }

    [Test]
    public async Task AFailedSendGetsTheSameAnswerAndIsLoggedWithoutTheAddress()
    {
        using var failing = new HoldFireApiFactory();
        using var client = failing.CreateClient();

        var account = await new TestAccounts(failing).CreateAsync();

        failing.Email.Failing = true;

        using var response = await client.PostAsJsonAsync("/sign-in/links", new LinkRequest(account.Email));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        Assert.That(failing.Logs.Lines.Where(line => line.Text.Contains(nameof(EmailKind.SignInLink))), Has.Exactly(1).Items);
        Assert.That(failing.Logs.Lines.Where(line => line.Text.Contains(account.Email!)), Is.Empty);
    }

    [Test]
    public async Task RequestsAreLimitedByTheAddressOurProxySawAndNotOneTheClientMadeUp()
    {
        using var limited = new HoldFireApiFactory();
        using var configured = limited.WithWebHostBuilder(builder => builder.UseSetting(
            $"{ClientAddressOptions.Section}:{nameof(ClientAddressOptions.LinkRequestsPerHour)}",
            "2"));
        using var client = configured.CreateClient();

        async Task<HttpStatusCode> AskFromAsync(string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/sign-in/links") { Content = JsonContent.Create(new LinkRequest("not an address")) };

            request.Headers.Add("X-Forwarded-For", forwardedFor);

            using var response = await client.SendAsync(request);

            return response.StatusCode;
        }

        var sameClient = await Task.WhenAll(
            AskFromAsync("198.51.100.1, 203.0.113.9, 10.0.0.2"),
            AskFromAsync("198.51.100.2, 203.0.113.9, 10.0.0.2"),
            AskFromAsync("198.51.100.3, 203.0.113.9, 10.0.0.2"));

        Assert.That(sameClient.Count(status => status == HttpStatusCode.TooManyRequests), Is.EqualTo(1));
        Assert.That(await AskFromAsync("203.0.113.10, 10.0.0.2"), Is.EqualTo(HttpStatusCode.Accepted));
    }
}
