using CampaignService.Data;
using CampaignService.Services;
using CampaignService.BackgroundJobs;
using CampaignService.Middleware;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

// Forwarded Headers for Reverse Proxy (SSL termination)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Kestrel Limits
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10MB
});

// Typed HttpClients with timeouts
builder.Services.AddHttpClient<GeminiService>(client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/");
    client.Timeout = TimeSpan.FromSeconds(60);
});

builder.Services.AddHttpClient<ImageGenerationService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(120);
});

builder.Services.AddScoped<CloudinaryService>();

// Background Scheduler (Automated Worker)
builder.Services.AddHostedService<CampaignGenerationJob>();

// PostgreSQL / Neon Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Global Exception Handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseForwardedHeaders();

// Configuration Validation
var requiredSettings = new Dictionary<string, string>
{
    ["ConnectionStrings:DefaultConnection"] = "Database connection string",
    ["Gemini:ApiKey"] = "Gemini API key",
    ["DashScope:ApiKey"] = "DashScope API key",
    ["Cloudinary:CloudName"] = "Cloudinary cloud name",
    ["Cloudinary:ApiKey"] = "Cloudinary API key",
    ["Cloudinary:ApiSecret"] = "Cloudinary API secret"
};

foreach (var (key, description) in requiredSettings)
{
    var value = builder.Configuration[key];
    if (string.IsNullOrWhiteSpace(value) || value.Contains("YOUR_"))
    {
        throw new InvalidOperationException(
            $"Missing or placeholder configuration: {description} ({key}). " +
            "Set this value in User Secrets or environment variables.");
    }
}

app.UseExceptionHandler();

// HTTPS Redirection in production
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    app.UseHsts();
}

// Health probe endpoint for container orchestrators
app.MapGet("/health", () => Results.Ok("Campaign Automation Worker Active"));

app.Run();