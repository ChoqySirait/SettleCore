using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using SettleCore.Api.Endpoints;
using SettleCore.Api.Middleware;
using SettleCore.Application;
using SettleCore.Infrastructure;
using SettleCore.Infrastructure.Persistence;
using SettleCore.Infrastructure.Persistence.Seeding;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

string[] allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? ["http://localhost:5173", "http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors("FrontendPolicy");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

if (app.Configuration.GetValue<bool>("Database:InitializeOnStartup"))
{
    await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
    SettleCoreDbContext dbContext = scope.ServiceProvider.GetRequiredService<SettleCoreDbContext>();
    await dbContext.Database.EnsureCreatedAsync();

    ChartOfAccountsSeeder seeder = scope.ServiceProvider.GetRequiredService<ChartOfAccountsSeeder>();
    await seeder.SeedDefaultIdrAccountsAsync();
}

app.MapHealthEndpoints();
app.MapDemoEndpoints(app.Environment.IsDevelopment());
app.MapIngestionEndpoints();
app.MapReconciliationEndpoints();
app.MapDisputeEndpoints();
app.MapLedgerEndpoints();

app.Run();

public partial class Program;
