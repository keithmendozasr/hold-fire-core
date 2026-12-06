using HoldFire.Api.Data;
using HoldFire.Api.Features.DevSignIn;
using HoldFire.Api.Features.Health;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.DataProtection;
using HoldFire.Api.Infrastructure.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddHoldFireObservability();
builder.AddHoldFireDataProtection();
builder.AddHoldFireData();
builder.AddHoldFireSessionAuthentication();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapDevSignInEndpoints(app.Environment);

app.Run();

public partial class Program;
