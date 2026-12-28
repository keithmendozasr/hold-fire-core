using System.Text.Json.Serialization;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.DevSignIn;
using HoldFire.Api.Features.Disclaimer;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Features.Health;
using HoldFire.Api.Features.Library;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.DataProtection;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.Api.Infrastructure.Media;
using HoldFire.Api.Infrastructure.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddHoldFireObservability();
builder.AddHoldFireDataProtection();
builder.AddHoldFireData();
builder.AddHoldFireSessionAuthentication();
builder.AddHoldFireMedia();
builder.AddHoldFireGrading();
builder.AddHoldFireEmail();
builder.Services.AddSingleton<AccountEmails>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapDevSignInEndpoints(app.Environment);
app.MapSessionEndpoints();
app.MapDisclaimerEndpoints();
app.MapAttemptEndpoints();
app.MapAttemptImageEndpoints();
app.MapResultEndpoints();
app.MapLibraryEndpoints();

app.Run();

public partial class Program;
