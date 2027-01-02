using Azure.Storage.Blobs;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Options;
using My_Life_Admin.Admin;
using My_Life_Admin.Ai;
using My_Life_Admin.Data;
using My_Life_Admin.Endpoints;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Prices;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;
using My_Life_Admin.Storage;

var builder = WebApplication.CreateBuilder(args);

var corsOrigins = builder.Configuration["Cors:AllowedOrigins"] ?? "http://localhost:4200";
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(corsOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .AllowAnyHeader()
        .AllowAnyMethod()));

var databaseUrl = builder.Configuration["DATABASE_URL"];
var usesPostgres = !string.IsNullOrWhiteSpace(databaseUrl);

if (usesPostgres)
{
    builder.Services.AddDbContext<ApplicationDbContext, PostgresApplicationDbContext>(options =>
        options.UseNpgsql(PostgresConnection.FromUrl(databaseUrl!), npgsql => npgsql.EnableRetryOnFailure()));
}
else
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
    {
        if (builder.Environment.IsDevelopment())
        {
            options.UseSqlite(builder.Configuration.GetConnectionString("SqliteConnection"));
        }
        else
        {
            var connectionString = builder.Configuration.GetConnectionString("SqlServerConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "No database is configured. Set DATABASE_URL for PostgreSQL, or the " +
                    "ConnectionStrings__SqlServerConnection environment variable for SQL Server " +
                    "(or the matching Azure App Service setting).");
            }

            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
        }
    });
}

builder.Services.Configure<RegistrationOptions>(
    builder.Configuration.GetSection(RegistrationOptions.SectionName));
builder.Services.AddAuthRateLimiter();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new UtcDateTimeConverter()));

var clientIpHeader = builder.Configuration["ClientIpHeader"];
var readsClientIpFromHeader = !string.IsNullOrWhiteSpace(clientIpHeader);
if (readsClientIpFromHeader)
{
    builder.Services.AddClientIpFromHeader(clientIpHeader!);
}

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IInviteRepository, InviteRepository>();
builder.Services.AddScoped<IAppSettingsStore, AppSettingsStore>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddHostedService<AdminApi>();
builder.Services.AddScoped<IEventRepository, EventRepository>();
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IChatMessageRepository, ChatMessageRepository>();
builder.Services.AddScoped<IReminderRepository, ReminderRepository>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<ILoginService, LoginService>();
builder.Services.AddScoped<IRegisterService, RegisterService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IChatService, ChatService>();
builder.Services.AddScoped<IReminderService, ReminderService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IDocumentEventSynchronizer, DocumentEventSynchronizer>();
builder.Services.AddScoped<DocumentEventBackfill>();
builder.Services.AddScoped<DocumentSizeBackfill>();
builder.Services.AddSingleton<UploadLock>();
builder.Services.AddHostedService<ReminderBackgroundService>();

var priceWatchSection = builder.Configuration.GetSection(PriceWatchOptions.SectionName);
var allowLocalShops = builder.Environment.IsDevelopment() &&
    priceWatchSection.GetValue<bool>(nameof(PriceWatchOptions.AllowLocalAddresses));
builder.Services.Configure<PriceWatchOptions>(priceWatchSection);
builder.Services.AddScoped<IPriceWatchRepository, PriceWatchRepository>();
builder.Services.AddScoped<IPriceWatchService, PriceWatchService>();
builder.Services.AddHostedService<PriceWatchBackgroundService>();
builder.Services.AddHttpClient<IPriceReader, ProductPageReader>(ProductPageReader.Configure)
    .ConfigurePrimaryHttpMessageHandler(() => PublicAddress.CreateHandler(allowLocalShops))
    .RemoveAllLoggers();

builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddSingleton<IPasswordResetMailer, PasswordResetMailer>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<ISessionValidator, SessionValidator>();
builder.Services.AddSingleton<AccountSessions>();

builder.Services.Configure<FileStorageOptions>(
    builder.Configuration.GetSection(FileStorageOptions.SectionName));

var fileStorageOptions = builder.Configuration
    .GetSection(FileStorageOptions.SectionName)
    .Get<FileStorageOptions>() ?? new FileStorageOptions();

if (string.IsNullOrWhiteSpace(fileStorageOptions.ConnectionString))
{
    builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
}
else
{
    builder.Services.AddSingleton(sp =>
    {
        var options = sp
            .GetRequiredService<IOptions<FileStorageOptions>>()
            .Value;

        return new BlobServiceClient(options.ConnectionString);
    });

    builder.Services.AddSingleton<IFileStorage, AzureBlobFileStorage>();
}

builder.Services.AddScoped<IUserSettingsRepository, UserSettingsRepository>();
builder.Services.AddScoped<IUserSettingsService, UserSettingsService>();

builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IAiQuota, AiQuota>();
var aiOptions = builder.Configuration.GetSection(AiOptions.SectionName).Get<AiOptions>() ?? new AiOptions();

if (aiOptions.IsConfigured)
{
    builder.Services.AddSingleton<IAiChatClient, AzureOpenAiChatClient>();
}
else if (aiOptions.HasAnyConnectionSetting)
{
    throw new InvalidOperationException(
        "Ai:Endpoint, Ai:ApiKey and Ai:Deployment must all be set to enable the AI assistant " +
        "(leave all of them empty to use the placeholder reply).");
}
else
{
    builder.Services.AddSingleton<IAiChatClient, PlaceholderAiChatClient>();
}

builder.Services.Configure<DocumentIntelligenceOptions>(
    builder.Configuration.GetSection(DocumentIntelligenceOptions.SectionName));
var documentIntelligenceOptions =
    builder.Configuration.GetSection(DocumentIntelligenceOptions.SectionName).Get<DocumentIntelligenceOptions>()
    ?? new DocumentIntelligenceOptions();

builder.Services.Configure<LocalOcrOptions>(builder.Configuration.GetSection(LocalOcrOptions.SectionName));

if (documentIntelligenceOptions.IsConfigured)
{
    builder.Services.AddSingleton<IDocumentAnalyzer, DocumentIntelligenceDocumentAnalyzer>();
}
else if (builder.Configuration.GetSection(LocalOcrOptions.SectionName).Get<LocalOcrOptions>() is { Enabled: true })
{
    builder.Services.AddSingleton<IDocumentAnalyzer, LocalDocumentAnalyzer>();
}
else
{
    builder.Services.AddSingleton<IDocumentAnalyzer, PlaceholderDocumentAnalyzer>();
}

builder.Services
    .AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer is required.")
    .Validate(o => !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Audience is required.")
    .Validate(o => o.ExpiresMinutes > 0, "Jwt:ExpiresMinutes must be greater than zero.")
    .Validate(o => !string.IsNullOrWhiteSpace(o.SigningKey), "Jwt:SigningKey is required.")
    .ValidateOnStart();

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? throw new InvalidOperationException("Jwt configuration section is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ClockSkew = TimeSpan.Zero
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var services = context.HttpContext.RequestServices;
                if (context.Principal?.GetUserId() is not { } userId ||
                    !services.GetRequiredService<AccountSessions>().TryStart(context.HttpContext, userId) ||
                    !await services.GetRequiredService<ISessionValidator>().IsValidAsync(context.Principal))
                {
                    context.Fail("The session has ended.");
                }
            }
        };
    });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

var app = builder.Build();

if (readsClientIpFromHeader)
{
    app.UseForwardedHeaders();
}

if (app.Environment.IsDevelopment() || usesPostgres)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.Migrate();
}

// Creates events for documents uploaded before events were generated from expiry dates.
using (var scope = app.Services.CreateScope())
{
    try
    {
        await scope.ServiceProvider.GetRequiredService<DocumentEventBackfill>().RunAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not create events for existing documents.");
    }
}

using (var scope = app.Services.CreateScope())
{
    try
    {
        // The app does not answer until this is done, so a slow storage must not hold it up.
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        await scope.ServiceProvider.GetRequiredService<DocumentSizeBackfill>().RunAsync(timeout.Token);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Could not save the file size of existing documents.");
    }
}

app.UseCors();

// Browsers and proxies check for a newer version, so a deploy is visible at once.
var staticFiles = new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
};

app.UseDefaultFiles();
app.UseStaticFiles(staticFiles);

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => new { status = "Healthy" }).AllowAnonymous();
app.MapAuthEndpoints();
app.MapEventEndpoints();
app.MapDashboardEndpoints();
app.MapDocumentEndpoints();
app.MapReminderEndpoints();
app.MapChatEndpoints();
app.MapUserSettingsEndpoints();
app.MapPriceWatchEndpoints();

app.MapFallbackToFile("index.html", staticFiles).AllowAnonymous();

app.Run();
