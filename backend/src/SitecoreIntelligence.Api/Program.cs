using System.Text;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using SitecoreIntelligence.Api.Middleware;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Infrastructure.AI;
using SitecoreIntelligence.Infrastructure.Diagnostics;
using SitecoreIntelligence.Infrastructure.Intelligence;
using SitecoreIntelligence.Infrastructure.Persistence;
using SitecoreIntelligence.Infrastructure.Providers.Mock;
using SitecoreIntelligence.Infrastructure.Providers.Sitecore;
using SitecoreIntelligence.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();

builder.Host.UseSerilog();

var connectionString = builder.Configuration.GetConnectionString("AppDatabase")
    ?? throw new InvalidOperationException("ConnectionStrings:AppDatabase is required.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddMemoryCache();
builder.Services.AddDataProtection();
builder.Services.AddScoped<SitecoreConnectionResolver>();
builder.Services.AddScoped<ISitecoreConnectionResolver>(sp => sp.GetRequiredService<SitecoreConnectionResolver>());

// Analytics Provider Selection via Configuration (Mock vs Sitecore)
var providerMode = builder.Configuration["Analytics:Provider"] ?? "Mock";
if (providerMode.Equals("Sitecore", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddScoped<IAnalyticsProvider, SitecoreReportingProvider>();
    builder.Services.AddScoped<ISitecoreContentProvider, SitecoreContentProvider>();
    builder.Services.AddScoped<ISitecoreXConnectProvider, SitecoreXConnectProvider>();
    builder.Services.AddScoped<ISitecoreReferenceDataProvider, SitecoreReferenceDataProvider>();
}
else
{
    builder.Services.AddScoped<IAnalyticsProvider, MockAnalyticsProvider>();
    builder.Services.AddScoped<ISitecoreContentProvider, MockSitecoreContentProvider>();
    builder.Services.AddScoped<ISitecoreXConnectProvider, MockSitecoreXConnectProvider>();
    builder.Services.AddScoped<ISitecoreReferenceDataProvider, MockSitecoreReferenceDataProvider>();
}

builder.Services.AddHttpClient("OpenAI", client =>
{
    client.Timeout = TimeSpan.FromSeconds(90);
});
builder.Services.AddHttpClient("Gemini", client =>
{
    client.Timeout = TimeSpan.FromSeconds(90);
});
builder.Services.AddScoped<AnalyticsService>();
builder.Services.AddScoped<IAnalyticsToolExecutor, AnalyticsToolRegistry>();
builder.Services.AddScoped<IAICompletionService, AICompletionService>();
builder.Services.AddScoped<IAIAssistantService, AIAssistantService>();
builder.Services.AddScoped<IMarketingIntelligenceService, MarketingIntelligenceService>();
builder.Services.AddScoped<IPredictiveAnalyticsService, PredictiveAnalyticsService>();
builder.Services.AddScoped<ISitecoreSyncService, SitecoreSyncService>();
builder.Services.AddScoped<IAnalyticsDataSourceHealth, AnalyticsDataSourceHealthService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();

// JWT Authentication
var jwtSecret = builder.Configuration["Jwt:SecretKey"]
    ?? throw new InvalidOperationException("Jwt:SecretKey must be configured.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "SitecoreIntelligence";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "SitecoreIntelligenceClients";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();

// CORS
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

// Hangfire (background jobs)
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connectionString));
builder.Services.AddHangfireServer();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("AppDatabase");

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sitecore AI Marketing Intelligence API",
        Version = "v1",
        Description = "Independent external API for Sitecore XP 10.5 read-only marketing analytics and AI intelligence."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Ensure database is migrated and seeded on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        await DbInitializer.InitializeAsync(db, app.Environment.IsDevelopment(), logger);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database initialization failed on startup.");
    }
}

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
