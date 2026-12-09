namespace HoldFire.Api.Infrastructure.Media;

public static class MediaExtensions
{
    /// <summary>Only the local folder store exists; the cloud store arrives with the Media storage decision.</summary>
    public static WebApplicationBuilder AddHoldFireMedia(this WebApplicationBuilder builder)
    {
        var root = builder.Configuration[FileSystemMediaStore.ConfigurationKey] ?? Path.Combine(AppContext.BaseDirectory, "media");

        builder.Services.AddSingleton<IMediaStore>(new FileSystemMediaStore(root));

        return builder;
    }
}
