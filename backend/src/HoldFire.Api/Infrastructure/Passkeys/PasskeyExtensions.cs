using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.PublicSite;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Infrastructure.Passkeys;

public static class PasskeyExtensions
{
    /// <summary>How long the browser waits for the device, and how long the server keeps the challenge (ADR 0005).</summary>
    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);

    public static WebApplicationBuilder AddHoldFirePasskeys(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddIdentityCore<Account>()
            .AddUserStore<PasskeyUserStore>();

        builder.Services
            .AddOptions<IdentityPasskeyOptions>()
            .Configure<IOptions<PublicSiteOptions>>((passkeys, site) =>
            {
                var origin = site.Value.Origin!.GetLeftPart(UriPartial.Authority);

                passkeys.ServerDomain = site.Value.PasskeyDomain;
                passkeys.ValidateOrigin = context => ValueTask.FromResult(!context.CrossOrigin && context.Origin == origin);
                passkeys.UserVerificationRequirement = "required";
                passkeys.ResidentKeyRequirement = "required";
                passkeys.AttestationConveyancePreference = "none";
                passkeys.AuthenticatorTimeout = ChallengeLifetime;
            });

        builder.Services.AddScoped<IPasskeyHandler<Account>, PasskeyHandler<Account>>();
        builder.Services.AddScoped<IPasskeyVerifier, IdentityPasskeyVerifier>();

        return builder;
    }
}
