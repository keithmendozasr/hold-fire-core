using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Passkeys;

/// <summary>PRD 0002 T3 and T6: a signed-in user adds and removes their own passkeys.</summary>
[TestFixture]
public class MyPasskeyTests
{
    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        factory = new HoldFireApiFactory();
        accounts = new TestAccounts(factory);
    }

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    private static async Task<HttpStatusCode> AddAsync(
        SessionClient client,
        SoftwarePasskey passkey)
    {
        using var begun = await client.PostAsync("/me/passkeys/options");

        if (!begun.IsSuccessStatusCode)
        {
            return begun.StatusCode;
        }

        using var added = await client.PostAsync(
            "/me/passkeys",
            passkey.Register((await begun.Content.ReadFromJsonAsync<PasskeyPrompt>())!));

        return added.StatusCode;
    }

    private static async Task<List<PasskeyView>> ListAsync(SessionClient client)
    {
        using var response = await client.GetAsync("/me/passkeys");

        return (await response.Content.ReadFromJsonAsync<List<PasskeyView>>())!;
    }

    private static async Task<HttpStatusCode> RemoveAsync(
        SessionClient client,
        Guid id)
    {
        using var response = await client.DeleteAsync($"/me/passkeys/{id}");

        return response.StatusCode;
    }

    [Test]
    public async Task ATraineeAddsAPasskeySignsInWithItAndRemovesIt()
    {
        var account = await accounts.CreateAsync();
        var passkey = new SoftwarePasskey();

        using var byLink = await accounts.SignInWithLinkAsync(account);

        Assert.That(await AddAsync(byLink, passkey), Is.EqualTo(HttpStatusCode.NoContent));

        using var byPasskey = await accounts.SignInWithPasskeyAsync(account, passkey);
        using var library = await byPasskey.GetAsync("/library");

        Assert.That(library.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var listed = (await ListAsync(byPasskey)).Single();

        Assert.That(listed.LastUsedAt, Is.EqualTo(factory.Clock.GetUtcNow()));
        Assert.That(await RemoveAsync(byPasskey, listed.Id), Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await ListAsync(byPasskey), Is.Empty);
    }

    [Test]
    public async Task AnAccountHoldsAtMostTenPasskeys()
    {
        using var trainee = await accounts.SignInWithLinkAsync(await accounts.CreateAsync());
        using var early = await trainee.PostAsync("/me/passkeys/options");

        var prompt = (await early.Content.ReadFromJsonAsync<PasskeyPrompt>())!;

        for (var added = 0; added < PasskeyRules.MaxPerAccount; added++)
        {
            Assert.That(await AddAsync(trainee, new SoftwarePasskey()), Is.EqualTo(HttpStatusCode.NoContent));
        }

        using var late = await trainee.PostAsync("/me/passkeys", new SoftwarePasskey().Register(prompt));

        Assert.That(late.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await AddAsync(trainee, new SoftwarePasskey()), Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task AnAdminKeepsAtLeastOnePasskey()
    {
        using var admin = await accounts.SignInNewAdminAsync();

        var first = (await ListAsync(admin)).Single();

        Assert.That(await RemoveAsync(admin, first.Id), Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await AddAsync(admin, new SoftwarePasskey()), Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await RemoveAsync(admin, first.Id), Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task NobodyRemovesAnotherUsersPasskey()
    {
        using var owner = await accounts.SignInNewAdminAsync();
        using var other = await accounts.SignInWithLinkAsync(await accounts.CreateAsync());

        var passkey = (await ListAsync(owner)).Single();

        Assert.That(await RemoveAsync(other, passkey.Id), Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(await ListAsync(owner), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task AnAdminSignedInAsATraineeCannotChangeTheAccountsPasskeys()
    {
        var account = await accounts.CreateAsync(AccountRole.Admin);
        var passkey = await accounts.SetUpPasskeyAsync(account);

        using var asAdmin = await accounts.SignInWithPasskeyAsync(account, passkey, SessionMode.Admin);
        using var asTrainee = await accounts.SignInWithPasskeyAsync(account, passkey, SessionMode.Trainee);

        Assert.That(await AddAsync(asAdmin, new SoftwarePasskey()), Is.EqualTo(HttpStatusCode.NoContent));

        var registered = await ListAsync(asAdmin);

        Assert.That(await AddAsync(asTrainee, new SoftwarePasskey()), Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(await RemoveAsync(asTrainee, registered[0].Id), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task APasskeyIsNotAddedOnceTheSessionHasEnded()
    {
        using var admin = await accounts.SignInNewAdminAsync();
        using var begun = await admin.PostAsync("/me/passkeys/options");

        var answer = new SoftwarePasskey().Register((await begun.Content.ReadFromJsonAsync<PasskeyPrompt>())!);

        await using var database = PostgresDatabase.CreateContext();
        await using var transaction = await database.Database.BeginTransactionAsync();

        await database.LockAccountAsync(admin.AccountId, CancellationToken.None);

        var adding = admin.PostAsync("/me/passkeys", answer);

        await PostgresDatabase.WaitUntilBlockingAsync(database);
        await SessionEnder.EndAllAsync(database, admin.AccountId, factory.Clock.GetUtcNow(), CancellationToken.None);
        await transaction.CommitAsync();

        using var added = await adding.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await database.Passkeys.CountAsync(passkey => passkey.AccountId == admin.AccountId), Is.EqualTo(1));
    }
}
