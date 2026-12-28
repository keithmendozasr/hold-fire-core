using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>PRD 0002 T3 and T6: sign-in with a passkey, and the choice an admin makes after it.</summary>
[TestFixture]
public class PasskeySignInTests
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

    private async Task<PasskeyPrompt> BeginAsync()
    {
        using var response = await anyone.PostAsync("/sign-in/passkey/options", null);

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<PasskeyPrompt>())!;
    }

    private async Task<HttpStatusCode> StatusOfSignInAsync(PasskeyAnswer answer)
    {
        using var response = await anyone.PostAsJsonAsync("/sign-in/passkey", answer);

        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> StatusOfAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        return response.StatusCode;
    }
}
