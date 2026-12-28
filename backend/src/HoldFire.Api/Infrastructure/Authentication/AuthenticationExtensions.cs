using HoldFire.Api.Features.Sessions;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace HoldFire.Api.Infrastructure.Authentication;

public static class AuthenticationExtensions
{
    public const string CookieName = "holdfire.session";

    public static WebApplicationBuilder AddHoldFireSessionAuthentication(this WebApplicationBuilder builder)
    {
        var securePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;

        builder.Services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = securePolicy;
                options.ExpireTimeSpan = SessionRules.TraineeMaxLength;
                options.SlidingExpiration = false;
                options.Events.OnValidatePrincipal = SessionValidator.ValidateAsync;
                options.Events.OnRedirectToLogin = context => WriteStatus(context.Response, StatusCodes.Status401Unauthorized);
                options.Events.OnRedirectToAccessDenied = context => WriteStatus(context.Response, StatusCodes.Status403Forbidden);
            });

        builder.Services.AddAuthorization(AccessPolicies.Configure);

        return builder;
    }

    private static Task WriteStatus(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;

        return Task.CompletedTask;
    }
}
