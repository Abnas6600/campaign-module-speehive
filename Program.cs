using CampaignService.Data;
using CampaignService.Services;
using CampaignService.BackgroundJobs;
using CampaignService.Middleware;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// Kestrel Limits (Phase 3.2)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10MB
});

// Swagger Services (Phase 8)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
    });
});

// Controller Services
builder.Services.AddControllers();

// CORS Configuration (Phase 4.1)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Rate Limiting Configuration (Phase 1.2)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddFixedWindowLimiter("Global", opt =>
    {
        opt.PermitLimit = 200;
        opt.Window = TimeSpan.FromMinutes(1);
    });
    options.AddFixedWindowLimiter("ReadOnly", opt =>
    {
        opt.PermitLimit = 100;
        opt.Window = TimeSpan.FromMinutes(1);
    });
    options.AddFixedWindowLimiter("AiGeneration", opt =>
    {
        opt.PermitLimit = 10;
        opt.Window = TimeSpan.FromMinutes(1);
    });
    options.AddFixedWindowLimiter("ImageGeneration", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
    });
    options.AddFixedWindowLimiter("BatchGeneration", opt =>
    {
        opt.PermitLimit = 1;
        opt.Window = TimeSpan.FromMinutes(5);
    });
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

// Background Scheduler (Option B)
builder.Services.AddHostedService<CampaignGenerationJob>();

// PostgreSQL / Neon Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Global Exception Handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Configuration Validation (Phase 12)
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

// Swagger UI
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// HTTPS & Security Headers (Phase 5.1)
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    app.UseHsts();
}

app.UseCors("AllowAngular"); // Phase 4.1
app.UseRateLimiter(); // Phase 1.2

// Enable Controllers
app.MapControllers();

// Home Endpoint
app.MapGet("/", () => "Campaign Service Running");

// Database Test Endpoint
app.MapGet("/db-test", async (AppDbContext db) =>
{
    try
    {
        await db.Database.OpenConnectionAsync();
        await db.Database.CloseConnectionAsync();

        return Results.Ok("Connected to Neon Database");
    }
    catch (Exception ex)
    {
        return Results.BadRequest(ex.Message);
    }
});

app.Run();