using HomebrewApp.Data;
using HomebrewApp.Features.Batches;
using HomebrewApp.Features.Health;
using HomebrewApp.Features.Recipes;
using HomebrewApp.Security;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var conn = builder.Configuration.GetConnectionString("App")
           ?? throw new InvalidOperationException(
               "Connection string 'ConnectionStrings:App' is not set. " +
               "In development, store it in the API's user secrets; see app/README.md, \"Run the API\".");

var apiKey = builder.Configuration["App:ApiKey"];
if (string.IsNullOrEmpty(apiKey))
{
    throw new InvalidOperationException("The API key 'App:ApiKey' is not set. " +
                                        "In development, store it in the API's user secrets; " +
                                        "see app/README.md, \"Run the API\".");
}

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi()
    .AddProblemDetails()
    .AddValidation();
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseNpgsql(conn);
    options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
});
builder.Services.AddSingleton(TimeProvider.System);

var allowedOrigins = builder.Configuration.GetSection("App:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
            .WithHeaders("Content-Type", ApiKeyFilter.HeaderName)
            .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var api = app.MapGroup("/api")
    .AddEndpointFilter(new ApiKeyFilter(apiKey));

api.MapHealthEndpoint()
    .MapRecipeEndpoints()
    .MapBatchEndpoints();

app.Run();
