using HoldFire.Api.Data;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>The active prompt version and banned phrase every fixture shares, stored once as the hand-loaded seed does.</summary>
public static class TestPrompts
{
    public const string BannedPhrase = "legally justified";

    public static readonly PromptVersion Active = new()
    {
        Id = Guid.CreateVersion7(),
        Number = 1,
        GradeInstructions = "[Test] Grade the answer.",
        FeedbackInstructions = "[Test] Give feedback.",
        QuestionsInstructions = "[Test] Ask questions.",
        Active = true,
        CreatedAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
    };

    public static async Task StoreAsync(HoldFireDbContext database)
    {
        database.PromptVersions.Add(Active);
        database.BannedPhrases.Add(new BannedPhrase { Id = Guid.CreateVersion7(), Phrase = BannedPhrase });

        await database.SaveChangesAsync();
    }
}
