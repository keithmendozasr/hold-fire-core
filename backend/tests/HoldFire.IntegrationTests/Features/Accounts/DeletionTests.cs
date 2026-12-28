using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Admin;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HoldFire.IntegrationTests.Features.Accounts;

/// <summary>PRD 0002 T4: asking for deletion and carrying it out. This fixture's dates are in 2037.</summary>
[TestFixture]
public class DeletionTests
{
    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    private SessionClient admin = null!;

    private Scheduling scheduling = null!;

    [SetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2037, 3, 1, 15, 40, 0, TimeSpan.Zero));
        accounts = new TestAccounts(factory);
        admin = await accounts.SignInNewAdminAsync();
        scheduling = await TestScenarios.CreateAsync(new DateOnly(2037, 2, 1));
    }

    [TearDown]
    public void StopApi()
    {
        admin.Dispose();
        factory.Dispose();
    }

    private static async Task<HttpStatusCode> StatusOfAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        return response.StatusCode;
    }

    /// <summary>Tables with a row that has this text in any column, so a table added later is checked too.</summary>
    private static async Task<List<string>> TablesHoldingAsync(string text)
    {
        await using var connection = new NpgsqlConnection(PostgresDatabase.ConnectionString);
        await using var list = new NpgsqlCommand("SELECT tablename FROM pg_tables WHERE schemaname = 'public'", connection);

        await connection.OpenAsync();

        var tables = new List<string>();

        await using (var reader = await list.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var holding = new List<string>();

        foreach (var table in tables)
        {
            await using var search = new NpgsqlCommand($"SELECT EXISTS (SELECT 1 FROM \"{table}\" t WHERE strpos(t::text, $1) > 0)", connection);

            search.Parameters.AddWithValue(text);

            if ((bool)(await search.ExecuteScalarAsync())!)
            {
                holding.Add(table);
            }
        }

        return holding;
    }

    private async Task<SessionClient> SignInAsync(Account account)
    {
        var trainee = await accounts.SignInWithLinkAsync(account);

        using var disclaimer = await trainee.PostAsync("/me/disclaimer");

        disclaimer.EnsureSuccessStatusCode();

        return trainee;
    }

    private Task<HttpStatusCode> DeleteAsync(Account account) => StatusOfAsync(admin.DeleteAsync($"/admin/accounts/{account.Id}"));

    [Test]
    public async Task ARequestDeletesNothingAndTellsTheTraineeAndTheAdmins()
    {
        var account = await accounts.CreateAsync();

        using var trainee = await SignInAsync(account);
        using var requested = await trainee.PostAsync("/me/deletion-request");
        using var pending = await admin.GetAsync("/admin/deletion-requests");

        var request = (await requested.Content.ReadFromJsonAsync<DeletionRequestView>())!;
        var listed = (await pending.Content.ReadFromJsonAsync<Page<AdminAccountView>>(SessionClient.Json))!;

        Assert.That(request.RequestedAt, Is.EqualTo(factory.Clock.GetUtcNow()));
        Assert.That(factory.Email.To(account.Email!).Single().Kind, Is.EqualTo(EmailKind.DeletionRequested));
        Assert.That(listed.Items.Single(item => item.Id == account.Id).DeletionRequestedAt, Is.EqualTo(request.RequestedAt));
        Assert.That(await StatusOfAsync(trainee.GetAsync("/library")), Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task AWithdrawnRequestCannotBeCarriedOut()
    {
        var account = await accounts.CreateAsync();

        using var trainee = await SignInAsync(account);

        await StatusOfAsync(trainee.PostAsync("/me/deletion-request"));

        Assert.That(await StatusOfAsync(trainee.DeleteAsync("/me/deletion-request")), Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await DeleteAsync(account), Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await TestAccounts.StoredAsync(account.Id)).DeletionRequestedAt, Is.Null);
    }

    [Test]
    public async Task ADisabledAndReenabledAccountKeepsItsRequest()
    {
        var account = await accounts.CreateAsync();

        using var trainee = await SignInAsync(account);

        await StatusOfAsync(trainee.PostAsync("/me/deletion-request"));
        await StatusOfAsync(admin.PostAsync($"/admin/accounts/{account.Id}/disable"));
        await StatusOfAsync(admin.PostAsync($"/admin/accounts/{account.Id}/enable"));

        Assert.That((await TestAccounts.StoredAsync(account.Id)).DeletionRequestedAt, Is.Not.Null);
    }
}
