using Kaizen.Api.Auth;
using Kaizen.Api.Errors;
using Kaizen.Api.Http;
using Kaizen.Api.Json;
using Kaizen.Api.OpenApi;
using Kaizen.Infrastructure;
using Kaizen.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
});

// Registered before AddProblemDetails, so it is the first writer that the framework asks.
builder.Services.AddSingleton<IProblemDetailsWriter, JsonProblemDetailsWriter>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemMetadata.Apply);
builder.Services.AddExceptionHandler<UnexpectedExceptionHandler>();
builder.Services.AddJson();
builder.Services.AddTrustedProxy();
builder.Services.AddSessionAuthentication();
builder.Services.AddGoogleSignIn();
builder.Services.AddContract();
builder.Services.AddInfrastructure();

var app = builder.Build();

if (args is [ContractFile.Command, var path])
{
    await ContractFile.WriteAsync(app.Services, path);

    return;
}

if (args is [DatabaseMigrator.Command])
{
    await DatabaseMigrator.MigrateAsync(app.Services);

    return;
}

if (args is [OwnerCommands.Grant])
{
    Environment.ExitCode = await OwnerCommands.GrantAsync(app.Services, Console.In, Console.Out);

    return;
}

if (args is [OwnerCommands.Show])
{
    Environment.ExitCode = await OwnerCommands.ShowAsync(app.Services, Console.Out);

    return;
}

app.RemoveUnconfiguredGoogle();
app.UseForwardedHeaders();
app.UseMiddleware<RequestIdMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<AppOriginMiddleware>();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.RunAsync();
