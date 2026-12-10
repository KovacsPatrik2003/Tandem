using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using Tandem.Api.Common;
using Tandem.Api.Features.Auth;
using Tandem.Api.Features.Comments;
using Tandem.Api.Features.Issues;
using Tandem.Api.Features.Labels;
using Tandem.Api.Features.Projects;
using Tandem.Api.Features.SystemInfo;
using Tandem.Api.Features.Users;
using Tandem.Infrastructure;
using Tandem.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);

// Docker secrets: every file is one setting, its name the key ("Database__Password" -> Database:Password).
builder.Configuration.AddKeyPerFile(builder.Configuration["SECRETS_PATH"] ?? "/run/secrets", optional: true);

// On SIGTERM keep serving in-flight requests while the proxy already routes new ones to other replicas.
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(15));

builder.Services.AddSerilog((services, config) => config
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddInfrastructure(builder.Configuration);

builder.Services
    .AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "tandem.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    // An API answers with status codes, never with redirects to a login page.
    options.Events.OnRedirectToLogin = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ServerInstance>();
builder.Services.AddProblemDetails();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddHealthChecks().AddDbContextCheck<TandemDbContext>("database");
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("APPLY_MIGRATIONS"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    await initializer.InitializeAsync();
}

app.UseServedByHeader();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging(options =>
{
    // Container health probes would otherwise flood the log.
    options.GetLevel = (ctx, _, ex) =>
        ex is null && ctx.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose : LogEventLevel.Information;
});

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Liveness for the orchestrator: no dependencies, so a database restart never restarts every API replica.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
// Readiness: includes the database.
app.MapHealthChecks("/health");

var api = app.MapGroup("/api").RequireAuthorization();
api.MapAuthEndpoints();
api.MapUserEndpoints();
api.MapProjectEndpoints();
api.MapLabelEndpoints();
api.MapIssueEndpoints();
api.MapCommentEndpoints();
api.MapSystemEndpoints();

app.Run();

public partial class Program;
