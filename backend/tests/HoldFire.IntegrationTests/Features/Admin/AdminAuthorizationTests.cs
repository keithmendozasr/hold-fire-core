using System.Net;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Admin;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HoldFire.IntegrationTests.Features.Admin;

/// <summary>
/// PRD 0002 T2: who may call each admin API. A feature that adds one adds a row to <see cref="Endpoints"/>. Record IDs
/// here belong to nothing, so an allowed caller changes nothing and gets any answer but 401 and 403.
/// </summary>
[TestFixture]
public class AdminAuthorizationTests
{
    /// <summary>Who may call an endpoint, from the widest group to the narrowest. A super-admin is in all three.</summary>
    public enum Group
    {
        Admins,

        ReasoningReaders,

        SuperAdmins,
    }

    private static readonly (string Method, string Path, Group Allowed)[] Endpoints =
    [
        ("POST", "/admin/accounts/search", Group.Admins),
        ("POST", "/admin/accounts", Group.Admins),
        ("GET", "/admin/accounts/{id:guid}", Group.Admins),
        ("DELETE", "/admin/accounts/{id:guid}", Group.Admins),
        ("GET", "/admin/deletion-requests", Group.Admins),
        ("POST", "/admin/accounts/{id:guid}/invitation", Group.Admins),
        ("POST", "/admin/accounts/{id:guid}/disable", Group.Admins),
        ("POST", "/admin/accounts/{id:guid}/enable", Group.Admins),
        ("POST", "/admin/accounts/{id:guid}/passkey-setup", Group.SuperAdmins),
        ("POST", "/admin/accounts/{id:guid}/role", Group.SuperAdmins),
        ("POST", "/admin/accounts/{id:guid}/reasoning-permission", Group.SuperAdmins),
        ("GET", "/admin/accounts/{id:guid}/attempts", Group.Admins),
        ("POST", "/admin/attempts/{id:guid}/reasoning", Group.ReasoningReaders),
        ("GET", "/admin/audit-log", Group.Admins),
    ];

    private HoldFireApiFactory factory = null!;

    private HttpClient anyone = null!;

    private SessionClient trainee = null!;

    private SessionClient disabled = null!;

    private SessionClient adminAsTrainee = null!;

    private SessionClient undecidedAdmin = null!;

    private SessionClient admin = null!;

    private SessionClient reader = null!;

    private SessionClient superAdmin = null!;

    [OneTimeSetUp]
    public async Task SignEveryoneIn()
    {
        factory = new HoldFireApiFactory();

        var accounts = new TestAccounts(factory);

        anyone = factory.CreateClient();
        trainee = await accounts.SignInWithLinkAsync(await accounts.CreateAsync());
        disabled = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);
        adminAsTrainee = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin, SessionMode.Trainee);
        undecidedAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin, mode: null);
        admin = await accounts.SignInNewAdminAsync();
        reader = await accounts.SignInNewAdminAsync();
        superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);

        await using var database = PostgresDatabase.CreateContext();

        await database.Accounts
            .Where(account => account.Id == reader.AccountId)
            .ExecuteUpdateAsync(update => update.SetProperty(account => account.CanReadReasoning, true));

        await database.Accounts
            .Where(account => account.Id == disabled.AccountId)
            .ExecuteUpdateAsync(update => update.SetProperty(account => account.Status, AccountStatus.Disabled));
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        SessionClient[] clients = [trainee, disabled, adminAsTrainee, undecidedAdmin, admin, reader, superAdmin];

        foreach (var client in clients)
        {
            client.Dispose();
        }

        anyone.Dispose();
        factory.Dispose();
    }

    private static IEnumerable<TestCaseData> EachEndpoint() =>
        Endpoints.Select(endpoint => new TestCaseData(endpoint.Method, endpoint.Path, endpoint.Allowed)
            .SetName($"OnlyTheRightAccountsMayCall({endpoint.Method} {endpoint.Path})"));

    private static async Task<string> AnswerAsync(
        Func<HttpMethod, string, Task<HttpResponseMessage>> send,
        string method,
        string path)
    {
        using var response = await send(new HttpMethod(method), path.Replace("{id:guid}", Guid.NewGuid().ToString()));

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "signed out",
            HttpStatusCode.Forbidden => "refused",
            _ => "allowed",
        };
    }

    [Test]
    public void TheTableHasEveryAdminApi()
    {
        var mapped = factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith(AdminEndpoints.Prefix, StringComparison.OrdinalIgnoreCase))
            .SelectMany(endpoint => endpoint.Metadata
                .GetRequiredMetadata<HttpMethodMetadata>()
                .HttpMethods
                .Select(method => (method, endpoint.RoutePattern.RawText!.TrimEnd('/'))));

        Assert.That(mapped, Is.EquivalentTo(Endpoints.Select(endpoint => (endpoint.Method, endpoint.Path))));
    }

    [TestCaseSource(nameof(EachEndpoint))]
    public async Task OnlyTheRightAccountsMayCall(
        string method,
        string path,
        Group allowed)
    {
        string AllowedIf(bool condition) => condition ? "allowed" : "refused";

        var answers = new Dictionary<string, string>
        {
            ["anonymous"] = await AnswerAsync((verb, url) => anyone.SendAsync(new HttpRequestMessage(verb, url)), method, path),
            ["disabled super-admin"] = await AnswerAsync(disabled.SendAsync, method, path),
            ["trainee"] = await AnswerAsync(trainee.SendAsync, method, path),
            ["super-admin signed in as a trainee"] = await AnswerAsync(adminAsTrainee.SendAsync, method, path),
            ["super-admin who has not chosen"] = await AnswerAsync(undecidedAdmin.SendAsync, method, path),
            ["admin"] = await AnswerAsync(admin.SendAsync, method, path),
            ["admin with the reasoning permission"] = await AnswerAsync(reader.SendAsync, method, path),
            ["super-admin"] = await AnswerAsync(superAdmin.SendAsync, method, path),
        };

        Assert.That(answers, Is.EquivalentTo(new Dictionary<string, string>
        {
            ["anonymous"] = "signed out",
            ["disabled super-admin"] = "signed out",
            ["trainee"] = "refused",
            ["super-admin signed in as a trainee"] = "refused",
            ["super-admin who has not chosen"] = "refused",
            ["admin"] = AllowedIf(allowed == Group.Admins),
            ["admin with the reasoning permission"] = AllowedIf(allowed is Group.Admins or Group.ReasoningReaders),
            ["super-admin"] = "allowed",
        }));
    }
}
