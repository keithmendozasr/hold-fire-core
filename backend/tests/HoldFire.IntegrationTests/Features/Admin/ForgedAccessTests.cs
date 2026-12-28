using System.Net;
using System.Security.Claims;
using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HoldFire.IntegrationTests.Features.Admin;

/// <summary>PRD 0002 T6: a trainee who tampers with their cookie gets no admin access.</summary>
[TestFixture]
public class ForgedAccessTests
{
    private HoldFireApiFactory factory = null!;

    private HttpClient http = null!;

    private Session session = null!;

    [OneTimeSetUp]
    public async Task SignInAsATrainee()
    {
        factory = new HoldFireApiFactory();
        http = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        var accounts = new TestAccounts(factory);

        using var trainee = await accounts.SignInWithLinkAsync(await accounts.CreateAsync());
        await using var database = PostgresDatabase.CreateContext();

        session = await database.Sessions.SingleAsync(s => s.AccountId == trainee.AccountId);
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        http.Dispose();
        factory.Dispose();
    }

    /// <summary>A cookie the server itself would sign, which is more than a trainee could make.</summary>
    private string CookieWith(
        Guid accountId,
        params Claim[] claims)
    {
        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var principal = SessionClaims.CreatePrincipal(accountId, session.Id, scheme);

        principal.AddIdentity(new ClaimsIdentity(claims, scheme));

        return factory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(scheme)
            .TicketDataFormat
            .Protect(new AuthenticationTicket(principal, scheme));
    }

    private async Task<HttpStatusCode> StatusWithAsync(
        string cookie,
        string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        request.Headers.Add("Cookie", $"{AuthenticationExtensions.CookieName}={cookie}");

        using var response = await http.SendAsync(request);

        return response.StatusCode;
    }

    [Test]
    public async Task ARoleInTheCookieGivesNothing()
    {
        var cookie = CookieWith(
            session.AccountId,
            new Claim(ClaimTypes.Role, nameof(AccountRole.SuperAdmin)),
            new Claim("role", nameof(AccountRole.SuperAdmin)));

        Assert.That(await StatusWithAsync(cookie, "/session"), Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await StatusWithAsync(cookie, "/admin/audit-log"), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task ASessionCannotBeUsedForAnotherAccount()
    {
        var admin = await new TestAccounts(factory).CreateAsync(AccountRole.SuperAdmin);

        Assert.That(await StatusWithAsync(CookieWith(admin.Id), "/session"), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task AnEditedCookieIsRefused()
    {
        var cookie = CookieWith(session.AccountId);
        var edited = $"{cookie[..^10]}{(cookie[^10] == 'A' ? 'B' : 'A')}{cookie[^9..]}";

        Assert.That(await StatusWithAsync(edited, "/session"), Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
