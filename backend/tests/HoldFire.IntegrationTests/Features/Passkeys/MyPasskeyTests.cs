using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;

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
}
