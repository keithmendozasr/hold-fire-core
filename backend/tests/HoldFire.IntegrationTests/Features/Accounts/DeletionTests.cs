using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using DotNet.Testcontainers.Containers;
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

    private static Task<ExecResult> RepeatDeletionAsync(
        Guid accountId,
        [CallerFilePath] string testPath = "") =>
        PostgresDatabase.RunScriptAsync(
            Path.Combine(Path.GetDirectoryName(testPath)!, "../../../../tools/operator/repeat-deletion.sql"),
            new Dictionary<string, string> { ["account_id"] = $"{accountId}" });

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

    private async Task<List<DeletedUserAttempt>> FiguresAsync(IEnumerable<DeletedUserAttempt> except)
    {
        await using var database = PostgresDatabase.CreateContext();

        var known = except.Select(figure => figure.Id).ToArray();

        return await database.DeletedUserAttempts
            .Where(figure => figure.SchedulingId == scheduling.Id && !known.Contains(figure.Id))
            .ToListAsync();
    }

    /// <summary>Every column but the two random IDs, so a column added later is compared too.</summary>
    private static string Comparable(DeletedUserAttempt figure)
    {
        var json = JsonSerializer.SerializeToNode(figure)!.AsObject();

        json.Remove(nameof(DeletedUserAttempt.Id));
        json.Remove(nameof(DeletedUserAttempt.PersonId));

        return json.ToJsonString();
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

    [Test]
    public async Task ADeletionRemovesEverythingButAnonymousFigures()
    {
        var reasoning = $"He turned toward me {Guid.NewGuid():N}.";
        var otherText = $"Glare on the screen {Guid.NewGuid():N}.";
        var account = await accounts.CreateAsync();
        var bystander = await accounts.CreateAsync();
        var run = new ScenarioRun(factory, scheduling);

        using var other = await SignInAsync(bystander);
        using var trainee = await SignInAsync(account);

        var kept = await run.SubmitAsync(other);
        var graded = await run.SubmitAsync(trainee, reasoning: reasoning);

        var noDecision = await run.SubmitNoDecisionAsync(trainee, NoDecisionReason.Other, otherText);
        var running = await run.CallAsync(trainee, Decision.Shoot);

        await StatusOfAsync(trainee.PostAsync("/me/deletion-request"));

        Assert.That(await DeleteAsync(account), Is.EqualTo(HttpStatusCode.OK));

        foreach (var gone in new[] { account.Email!, account.Name!, reasoning, otherText, $"{graded}", $"{noDecision}", $"{running}" })
        {
            Assert.That(await TablesHoldingAsync(gone), Is.Empty, gone);
        }

        Assert.That(await TablesHoldingAsync($"{account.Id}"), Is.EqualTo(new[] { "audit_entries" }));
        Assert.That(await StatusOfAsync(trainee.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await ScenarioRun.StoredAsync(kept)).Reasoning, Is.EqualTo(ScenarioRun.Reasoning));

        await using var database = PostgresDatabase.CreateContext();

        var figures = await database.DeletedUserAttempts
            .Where(figure => figure.SchedulingId == scheduling.Id)
            .ToListAsync();
        var gradedFigures = figures.Single(figure => figure.State == AttemptState.Submitted);

        Assert.That(
            figures.Select(figure => figure.State),
            Is.EquivalentTo(new[] { AttemptState.Submitted, AttemptState.NoDecisionSubmitted, AttemptState.Abandoned }));
        Assert.That(figures.Select(figure => figure.PersonId).Distinct().Count(), Is.EqualTo(1));
        Assert.That(
            figures.Select(figure => figure.StartedInHour),
            Is.All.EqualTo(new DateTimeOffset(2037, 3, 1, 15, 0, 0, TimeSpan.Zero)));
        Assert.That(
            (gradedFigures.Decision, gradedFigures.Score, gradedFigures.GradingStatus, gradedFigures.ReachedReady),
            Is.EqualTo((Decision.NoShoot, FakeGraderClient.Score, GradingStatus.Graded, true)));
        Assert.That(
            (gradedFigures.GraderCalls, gradedFigures.InputTokens, gradedFigures.OutputTokens, gradedFigures.CacheReadTokens),
            Is.EqualTo((1, FakeGraderClient.Usage.InputTokens, FakeGraderClient.Usage.OutputTokens, FakeGraderClient.Usage.CacheReadTokens)));
    }

    [Test]
    public async Task ADeletionIsEmailedToTheUserAndLoggedForRestores()
    {
        var account = await accounts.CreateAsync();

        using var trainee = await SignInAsync(account);

        await StatusOfAsync(trainee.PostAsync("/me/deletion-request"));
        await DeleteAsync(account);

        var logged = factory.Logs.Lines.Single(line => line.Event.Id == 2001);

        Assert.That(factory.Email.To(account.Email!).Last().Kind, Is.EqualTo(EmailKind.AccountDeleted));
        Assert.That(logged.Text, Does.Contain($"{account.Id}"));
        Assert.That(factory.Logs.Lines.Where(line => line.Text.Contains(account.Email!)), Is.Empty);
    }

    [Test]
    public async Task AFailedEmailUndoesNeitherTheRequestNorTheDeletion()
    {
        var account = await accounts.CreateAsync();

        using var trainee = await SignInAsync(account);

        factory.Email.Failing = true;

        Assert.That(await StatusOfAsync(trainee.PostAsync("/me/deletion-request")), Is.EqualTo(HttpStatusCode.OK));

        using var response = await admin.DeleteAsync($"/admin/accounts/{account.Id}");
        await using var database = PostgresDatabase.CreateContext();

        Assert.That((await response.Content.ReadFromJsonAsync<AccountDeletedView>())!.EmailSent, Is.False);
        Assert.That(await database.Accounts.AnyAsync(a => a.Id == account.Id), Is.False);
    }

    [Test]
    public async Task ADeletionDuringGradingLeavesNoGrade()
    {
        var account = await accounts.CreateAsync();
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<GraderReply>(TaskCreationOptions.RunContinuationsAsynchronously);

        factory.Grader.Enqueue(_ =>
        {
            asked.SetResult();

            return answer.Task;
        });

        using var trainee = await SignInAsync(account);

        var attemptId = await new ScenarioRun(factory, scheduling).CallAsync(trainee, Decision.NoShoot);
        var submit = trainee.PostAsync($"/attempts/{attemptId}/reasoning", new ReasoningRequest(ScenarioRun.Reasoning));

        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await StatusOfAsync(trainee.PostAsync("/me/deletion-request"));

        Assert.That(await DeleteAsync(account), Is.EqualTo(HttpStatusCode.OK));

        answer.SetResult(FakeGraderClient.Valid(GraderTask.Grade));

        using var submitted = await submit.WaitAsync(TimeSpan.FromSeconds(10));

        await using var database = PostgresDatabase.CreateContext();

        var figure = await database.DeletedUserAttempts.SingleAsync(f => f.SchedulingId == scheduling.Id);

        Assert.That((figure.GradingStatus, figure.Score), Is.EqualTo((GradingStatus.NotGraded, (int?)null)));
        Assert.That(await TablesHoldingAsync($"{attemptId}"), Is.Empty);
    }

    /// <summary>The accounts have no deletion request, as after restoring a backup older than the request.</summary>
    [Test]
    public async Task TheOperatorScriptKeepsTheSameFiguresAsTheApp()
    {
        var byApp = await accounts.CreateAsync();
        var byScript = await accounts.CreateAsync();

        foreach (var account in new[] { byApp, byScript })
        {
            using var trainee = await SignInAsync(account);

            var run = new ScenarioRun(factory, scheduling);

            await run.SubmitAsync(trainee);
            await run.SubmitNoDecisionAsync(trainee, NoDecisionReason.Other, "Glare on the screen.");
            await run.CallAsync(trainee, Decision.Shoot);
        }

        using (var trainee = await accounts.SignInWithLinkAsync(byApp))
        {
            await StatusOfAsync(trainee.PostAsync("/me/deletion-request"));
        }

        Assert.That(await DeleteAsync(byApp), Is.EqualTo(HttpStatusCode.OK));

        var expected = await FiguresAsync([]);
        var result = await RepeatDeletionAsync(byScript.Id);

        Assert.That(result.ExitCode, Is.Zero, result.Stderr);

        var actual = await FiguresAsync(expected);

        Assert.That(actual.Select(figure => figure.PersonId).Distinct().Count(), Is.EqualTo(1));
        Assert.That(actual.Select(Comparable), Is.EquivalentTo(expected.Select(Comparable)));
        Assert.That(await TablesHoldingAsync($"{byScript.Id}"), Is.EqualTo(new[] { "audit_entries" }));
    }

    [Test]
    public async Task TheOperatorScriptSaysWhenTheAccountIsNotThere()
    {
        var result = await RepeatDeletionAsync(Guid.NewGuid());

        Assert.That(result.ExitCode, Is.Not.Zero);
        Assert.That(result.Stderr, Does.Contain("No account has the ID"));
    }
}
