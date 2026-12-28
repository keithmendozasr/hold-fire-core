using System.Linq.Expressions;
using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Sessions;

/// <summary>The session limits of ADR 0005. A session with no choice made yet gets the admin limits, since only an admin has one.</summary>
public static class SessionRules
{
    public static readonly TimeSpan TraineeIdleLimit = TimeSpan.FromHours(6);

    public static readonly TimeSpan TraineeMaxLength = TimeSpan.FromHours(12);

    public static readonly TimeSpan AdminIdleLimit = TimeSpan.FromHours(1);

    public static readonly TimeSpan AdminMaxLength = TimeSpan.FromHours(4);

    /// <summary>Saves a write on every request. A session can end this much early for lack of use.</summary>
    public static readonly TimeSpan UseRecordedEvery = TimeSpan.FromMinutes(1);

    public static bool IsExpired(
        Session session,
        DateTimeOffset now)
    {
        var (idleLimit, maxLength) = session.Mode == SessionMode.Trainee
            ? (TraineeIdleLimit, TraineeMaxLength)
            : (AdminIdleLimit, AdminMaxLength);

        return session.LastUsedAt + idleLimit <= now || session.CreatedAt + maxLength <= now;
    }

    /// <summary>The sessions nobody has ended although <see cref="IsExpired"/> holds, in a form the database can run.</summary>
    public static Expression<Func<Session, bool>> IsExpiredUnnoticed(DateTimeOffset now)
    {
        var traineeIdleSince = now - TraineeIdleLimit;
        var traineeCreated = now - TraineeMaxLength;
        var adminIdleSince = now - AdminIdleLimit;
        var adminCreated = now - AdminMaxLength;

        return session =>
            session.EndedAt == null &&
            (session.Mode == SessionMode.Trainee
                ? session.LastUsedAt <= traineeIdleSince || session.CreatedAt <= traineeCreated
                : session.LastUsedAt <= adminIdleSince || session.CreatedAt <= adminCreated);
    }
}
