using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Containers;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Audit;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.Api.Infrastructure.Tokens;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>
/// PRD 0002 T3: the operator script creates the first super-admin and recovers one (15.3). The script takes the time
/// from the database, so this fixture's clock starts at the real time.
/// </summary>
[TestFixture]
public partial class SuperAdminScriptTests
{
    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    private HttpClient anyone = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        accounts = new TestAccounts(factory);
        anyone = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        anyone.Dispose();
        factory.Dispose();
    }

    [GeneratedRegex(@"^https://app\.holdfire\.app/passkey-setup#([\w-]{43})\s*$", RegexOptions.Multiline)]
    private static partial Regex Link();

    private static string ScriptPath([CallerFilePath] string testPath = "") =>
        Path.Combine(Path.GetDirectoryName(testPath)!, "../../../../tools/operator/super-admin.sql");

    private static Task<ExecResult> RunAsync(string email) =>
        PostgresDatabase.RunScriptAsync(
            ScriptPath(),
            new Dictionary<string, string> { ["email"] = email, ["public_address"] = "https://app.holdfire.app" });

    private static string TokenIn(ExecResult result)
    {
        Assert.That(result.ExitCode, Is.Zero, result.Stderr);

        return Link().Match(result.Stdout).Groups[1].Value;
    }

    private static async Task<List<AuditEntry>> AuditOfAsync(Guid accountId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.AuditEntries
            .Where(entry => entry.TargetId == accountId)
            .OrderBy(entry => entry.Id)
            .ToListAsync();
    }

    private async Task<SoftwarePasskey> RegisterAsync(string token)
    {
        var passkey = new SoftwarePasskey();

        using var begun = await anyone.PostAsJsonAsync("/passkey-setup/options", new PasskeySetupOptionsRequest(token));

        var answer = passkey.Register((await begun.Content.ReadFromJsonAsync<PasskeyPrompt>())!);

        using var response = await anyone.PostAsJsonAsync(
            "/passkey-setup",
            new PasskeySetupRequest(token, null, answer.ChallengeId, answer.Credential));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        return passkey;
    }

    [Test]
    public async Task ItCreatesTheFirstSuperAdmin()
    {
        var email = $"first-{Guid.NewGuid():N}@holdfire.app";
        var passkey = await RegisterAsync(TokenIn(await RunAsync($" {email.ToUpperInvariant()} ")));

        await using var database = PostgresDatabase.CreateContext();

        var account = await database.Accounts.SingleAsync(a => a.Email == email);

        using var session = await accounts.SignInWithPasskeyAsync(account, passkey, SessionMode.Admin);

        var audit = await AuditOfAsync(account.Id);

        Assert.That(account.Role, Is.EqualTo(AccountRole.SuperAdmin));
        Assert.That(account.SetUpAt, Is.Not.Null);
        Assert.That(
            audit.Where(entry => entry.ActorAccountId is null).Select(entry => (entry.Action, entry.Role)),
            Is.EqualTo(new (AuditAction, AccountRole?)[]
            {
                (AuditAction.AccountCreated, AccountRole.SuperAdmin),
                (AuditAction.PasskeySetupLinkIssued, null),
            }));
    }

    [Test]
    public async Task ItRecoversASuperAdminByRemovingPasskeysAndEndingSessions()
    {
        var account = await accounts.CreateAsync(AccountRole.SuperAdmin);
        var lost = await accounts.SetUpPasskeyAsync(account);

        using var before = await accounts.SignInWithPasskeyAsync(account, lost, SessionMode.Admin);

        var token = TokenIn(await RunAsync(account.Email!));

        using var ended = await before.GetAsync("/session");
        using var begun = await anyone.PostAsync("/sign-in/passkey/options", null);
        using var withLost = await anyone.PostAsJsonAsync(
            "/sign-in/passkey",
            lost.SignIn((await begun.Content.ReadFromJsonAsync<PasskeyPrompt>())!));
        using var after = await accounts.SignInWithPasskeyAsync(account, await RegisterAsync(token), SessionMode.Admin);

        Assert.That(ended.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(withLost.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task ItsLinkLastsTenMinutes()
    {
        var token = TokenIn(await RunAsync($"late-{Guid.NewGuid():N}@holdfire.app"));

        await using var database = PostgresDatabase.CreateContext();

        var hash = SecretTokens.Hash(token);
        var link = await database.AccountLinks.SingleAsync(l => l.TokenHash == hash);

        Assert.That(link.ExpiresAt - link.CreatedAt, Is.EqualTo(TimeSpan.FromMinutes(10)));
    }

    [TestCase(AccountRole.Admin, AccountStatus.Active)]
    [TestCase(AccountRole.SuperAdmin, AccountStatus.Disabled)]
    public async Task ItLeavesEveryOtherAccountAlone(
        AccountRole role,
        AccountStatus status)
    {
        var account = await accounts.CreateAsync(role, status: status);
        var result = await RunAsync(account.Email!);
        var stored = await TestAccounts.StoredAsync(account.Id);

        Assert.That(result.ExitCode, Is.Not.Zero);
        Assert.That(result.Stdout, Does.Not.Contain("passkey-setup#"));
        Assert.That((stored.Role, stored.Status), Is.EqualTo((role, status)));
        Assert.That(await AuditOfAsync(account.Id), Is.Empty);
    }

    [TestCase("someone@example.com")]
    [TestCase("someone@holdfire.app.example.com")]
    [TestCase("'; DELETE FROM accounts; --@holdfire.app")]
    public async Task ItRefusesAnAddressOutsideHoldFire(string email)
    {
        var result = await RunAsync(email);

        Assert.That(result.ExitCode, Is.Not.Zero);
        Assert.That(result.Stderr, Does.Contain("must have an @holdfire.app email address"));
    }
}
