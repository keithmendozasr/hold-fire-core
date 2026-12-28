using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.SignIn;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>PRD 0002 T3: an admin registers a passkey with their invitation or a setup link.</summary>
[TestFixture]
public class PasskeySetupTests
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

    private async Task<PasskeyPrompt> BeginAsync(string token)
    {
        using var response = await anyone.PostAsJsonAsync("/passkey-setup/options", new PasskeySetupOptionsRequest(token));

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<PasskeyPrompt>())!;
    }

    private Task<HttpResponseMessage> RegisterAsync(
        string token,
        PasskeyAnswer answer,
        string? name = "Test Admin") =>
        anyone.PostAsJsonAsync("/passkey-setup", new PasskeySetupRequest(token, name, answer.ChallengeId, answer.Credential));

    private static async Task<int> PasskeysOfAsync(Account account)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Passkeys.CountAsync(passkey => passkey.AccountId == account.Id);
    }
}
