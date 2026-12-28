using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.SignIn;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>Stores accounts and their links straight in the database, for tests that start from an account that is already there.</summary>
public sealed class TestAccounts(HoldFireApiFactory factory)
{
    public static async Task<Account> StoredAsync(Guid accountId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Accounts.SingleAsync(account => account.Id == accountId);
    }

    /// <summary>Every address is new, so fixtures that share the database never meet each other's accounts.</summary>
    public async Task<Account> CreateAsync(
        AccountRole role = AccountRole.Trainee,
        bool setUp = true,
        AccountStatus status = AccountStatus.Active)
    {
        await using var database = PostgresDatabase.CreateContext();

        var now = factory.Clock.GetUtcNow();
        var id = Guid.CreateVersion7();
        var domain = role == AccountRole.Trainee ? "@example.com" : EmailAddresses.AdminDomain;
        var account = new Account
        {
            Id = id,
            Email = $"user-{id:N}{domain}",
            Name = setUp ? $"Test Person {id:N}" : null,
            Role = role,
            Status = status,
            CreatedAt = now,
            SetUpAt = setUp ? now : null,
        };

        database.Accounts.Add(account);
        await database.SaveChangesAsync();

        return account;
    }

    /// <summary>A link's token, without the email and the fixed wait of asking for one.</summary>
    public async Task<string> IssueLinkAsync(
        Account account,
        LinkPurpose purpose)
    {
        await using var database = PostgresDatabase.CreateContext();

        var token = await AccountLinks.TryIssueAsync(database, account, purpose, factory.Clock.GetUtcNow(), CancellationToken.None);

        return token ?? throw new InvalidOperationException("The account has had its links for this hour.");
    }

    public async Task<SessionClient> SignInWithLinkAsync(Account account)
    {
        using var http = factory.CreateClient();
        using var response = await http.PostAsJsonAsync("/sign-in/link", new LinkSignInRequest(await IssueLinkAsync(account, LinkPurpose.SignIn)));

        response.EnsureSuccessStatusCode();

        return SessionClient.FromSignIn(factory, response, account.Id);
    }
}
