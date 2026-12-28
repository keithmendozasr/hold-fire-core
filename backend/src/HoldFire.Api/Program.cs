using System.Text.Json.Serialization;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Admin;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.DevSignIn;
using HoldFire.Api.Features.Disclaimer;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Features.Health;
using HoldFire.Api.Features.Library;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.ClientAddress;
using HoldFire.Api.Infrastructure.DataProtection;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.Api.Infrastructure.Media;
using HoldFire.Api.Infrastructure.Observability;
using HoldFire.Api.Infrastructure.Passkeys;
using HoldFire.Api.Infrastructure.PublicSite;

var builder = WebApplication.CreateBuilder(args);

builder.AddHoldFireObservability();
builder.AddHoldFireDataProtection();
builder.AddHoldFireData();
builder.AddHoldFireSessionAuthentication();
builder.AddHoldFireMedia();
builder.AddHoldFireGrading();
builder.AddHoldFireEmail();
builder.AddHoldFirePublicSite();
builder.AddHoldFirePasskeys();
builder.AddHoldFireClientAddressLimits();
builder.Services.AddSingleton<AccountEmails>();
builder.Services.AddSingleton<LinkAddresses>();
builder.Services.AddScoped<LinkRequestHandler>();
builder.Services.AddScoped<PasskeyCeremonies>();
builder.Services.AddScoped<AccountAdministration>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapDevSignInEndpoints(app.Environment);
app.MapSessionEndpoints();
app.MapSignInEndpoints();
app.MapPasskeySignInEndpoints();
app.MapPasskeySetupEndpoints();
app.MapMyPasskeyEndpoints();
app.MapDeletionRequestEndpoints();
app.MapAdminEndpoints();
app.MapDisclaimerEndpoints();
app.MapAttemptEndpoints();
app.MapAttemptImageEndpoints();
app.MapResultEndpoints();
app.MapLibraryEndpoints();

app.Run();

public partial class Program;
