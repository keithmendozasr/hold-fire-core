using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Admin;

public sealed record Page<T>(
    IReadOnlyList<T> Items,
    int Number,
    int Size,
    int Total);

public static class PageExtensions
{
    public const int Size = 50;

    /// <summary>The caller sorts by something unique last, or a row could show up on two pages.</summary>
    public static async Task<Page<T>> ToPageAsync<T>(
        this IQueryable<T> sorted,
        int? number,
        CancellationToken cancellationToken)
    {
        var page = Math.Clamp(number ?? 1, 1, int.MaxValue / Size);
        var total = await sorted.CountAsync(cancellationToken);
        var items = await sorted
            .Skip((page - 1) * Size)
            .Take(Size)
            .ToListAsync(cancellationToken);

        return new Page<T>(items, page, Size, total);
    }
}
