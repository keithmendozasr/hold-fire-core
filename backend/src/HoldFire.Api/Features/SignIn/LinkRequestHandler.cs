using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.SignIn;

/// <summary>Works out what to send when someone asks for a sign-in link. What it did is never told to the one who asked.</summary>
public sealed class LinkRequestHandler(
    HoldFireDbContext database,
    LinkAddresses addresses,
    AccountEmails emails,
    Mailer mailer,
    TimeProvider timeProvider)
{
    /// <summary>Spaces the emails to an admin so that no more go out in an hour than links to a trainee.</summary>
    private static readonly TimeSpan ReminderEvery = TimeSpan.FromHours(1) / AccountLinks.MaxPerHour;

    public async Task HandleAsync(
        string email,
        CancellationToken cancellationToken)
    {
        if (await PrepareAsync(email, cancellationToken) is { } message)
        {
            await mailer.TrySendAsync(message, cancellationToken);
        }
    }

    private async Task<EmailMessage?> PrepareAsync(
        string email,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var accountId = await database.Accounts
            .Where(a => a.Email == email)
            .Select(a => a.Id)
            .SingleOrDefaultAsync(cancellationToken);
        var account = await database.LockAccountAsync(accountId, cancellationToken);

        if (account is not { Status: AccountStatus.Active })
        {
            return null;
        }

        var message = account.Role == AccountRole.Trainee
            ? await IssueAsync(account, email, cancellationToken)
            : Remind(account, email);

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return message;
    }

    /// <summary>A trainee who has not set up their account gets their invitation again, since a sign-in link would skip it.</summary>
    private async Task<EmailMessage?> IssueAsync(
        Account account,
        string email,
        CancellationToken cancellationToken)
    {
        var purpose = account.SetUpAt is null ? LinkPurpose.Invitation : LinkPurpose.SignIn;
        var token = await AccountLinks.TryIssueAsync(database, account, purpose, timeProvider.GetUtcNow(), cancellationToken);

        if (token is null)
        {
            return null;
        }

        var link = addresses.For(purpose, account.Role, token);
        var lifetime = AccountLinks.LifetimeOf(purpose, account.Role);

        return purpose == LinkPurpose.Invitation
            ? emails.Invitation(email, link, lifetime)
            : emails.SignInLink(email, link, lifetime);
    }

    private EmailMessage? Remind(
        Account account,
        string email)
    {
        var now = timeProvider.GetUtcNow();

        if (account.PasskeyReminderSentAt + ReminderEvery > now)
        {
            return null;
        }

        account.PasskeyReminderSentAt = now;

        return emails.UseYourPasskey(email);
    }
}
