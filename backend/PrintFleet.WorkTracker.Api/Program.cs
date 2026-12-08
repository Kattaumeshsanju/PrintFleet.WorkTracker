using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PrintFleet.WorkTracker.Api.Authentication;
using PrintFleet.WorkTracker.Api.Data;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Middleware;
using PrintFleet.WorkTracker.Api.Services;
using PrintFleet.WorkTracker.Api.Validators;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // A published release (web app in wwwroot next to the exe) reads settings and pages from its own folder,
    // whatever the working folder is. As a Windows service that would otherwise be System32.
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() || File.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot", "index.html"))
        ? AppContext.BaseDirectory
        : default
});
builder.Configuration.AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.local.json", optional: true, reloadOnChange: true);
builder.Host.UseWindowsService(options => options.ServiceName = "WorkTracker");

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection before starting the API.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

var signingKey = JwtSigningKey.Resolve(builder.Configuration["Jwt:Key"], builder.Environment.IsDevelopment());
builder.Services.AddSingleton(signingKey);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddMemoryCache();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = signingKey.SecurityKey,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents { OnTokenValidated = SessionCheck.OnTokenValidated };
    });

// Sign-in, Microsoft sign-in and invitation links are public, so limit how fast one address can call them.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, ct) => new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
        new { message = "Too many attempts from this network. Wait a minute and try again." }, ct));
    options.AddPolicy("public-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Behind the HTTPS proxy on the same machine, trust its client address and scheme headers.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

builder.Services.AddAuthorization();
builder.Services.AddControllers(options => options.Filters.Add(new ValidationActionFilter()));
builder.Services.AddScoped<IValidator<SaveDepartmentRequest>, SaveDepartmentRequestValidator>();
builder.Services.AddScoped<IValidator<AssignDepartmentMemberRequest>, AssignDepartmentMemberRequestValidator>();
builder.Services.AddScoped<IValidator<SaveDepartmentTeamRequest>, SaveDepartmentTeamRequestValidator>();
builder.Services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
builder.Services.AddScoped<IValidator<MicrosoftLoginRequest>, MicrosoftLoginRequestValidator>();
builder.Services.AddScoped<IValidator<ChangePasswordRequest>, ChangePasswordRequestValidator>();
builder.Services.AddScoped<IValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();
builder.Services.AddScoped<IValidator<SaveUserRequest>, SaveUserRequestValidator>();
builder.Services.AddScoped<IValidator<SaveProjectRequest>, SaveProjectRequestValidator>();
builder.Services.AddScoped<IValidator<SaveDepartmentPlanRequest>, SaveDepartmentPlanRequestValidator>();
builder.Services.AddScoped<IValidator<SetOrganizationRoleRequest>, SetOrganizationRoleRequestValidator>();
builder.Services.AddScoped<IValidator<EnsureSheetRequest>, EnsureSheetRequestValidator>();
builder.Services.AddScoped<IValidator<SaveTaskRequest>, SaveTaskRequestValidator>();
builder.Services.AddScoped<IValidator<SaveDailyEntryRequest>, SaveDailyEntryRequestValidator>();
builder.Services.AddScoped<IValidator<SubmitDayRequest>, SubmitDayRequestValidator>();
builder.Services.AddScoped<IValidator<MarkDayRequest>, MarkDayRequestValidator>();
builder.Services.AddScoped<IValidator<ReopenDayRequest>, ReopenDayRequestValidator>();
builder.Services.AddScoped<IValidator<AddTeamMemberRequest>, AddTeamMemberRequestValidator>();
builder.Services.AddScoped<IValidator<InviteTeamMemberRequest>, InviteTeamMemberRequestValidator>();
builder.Services.AddScoped<IValidator<AcceptInvitationRequest>, AcceptInvitationRequestValidator>();
builder.Services.AddScoped<IValidator<SendTeamNoticeRequest>, SendTeamNoticeRequestValidator>();
builder.Services.AddScoped<IValidator<SaveWorkCategoryRequest>, SaveWorkCategoryRequestValidator>();
builder.Services.AddScoped<IValidator<SaveInitiativeRequest>, SaveInitiativeRequestValidator>();
builder.Services.AddScoped<IValidator<SaveMilestoneRequest>, SaveMilestoneRequestValidator>();
builder.Services.AddScoped<IValidator<SaveResearchRecordRequest>, SaveResearchRecordRequestValidator>();
builder.Services.AddScoped<IValidator<CreateCeoRequest>, CreateCeoRequestValidator>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IDepartmentAccess, DepartmentAccess>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.Configure<MicrosoftLoginOptions>(builder.Configuration.GetSection("MicrosoftLogin"));
builder.Services.AddSingleton<IMicrosoftIdTokenValidator, MicrosoftIdTokenValidator>();
builder.Services.AddScoped<IMicrosoftLoginService, MicrosoftLoginService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IDepartmentPlanService, DepartmentPlanService>();
builder.Services.AddScoped<IOrganizationService, OrganizationService>();
builder.Services.AddScoped<IOrganizationAccessService, OrganizationAccessService>();
builder.Services.AddScoped<IMonthlyWorkService, MonthlyWorkService>();
builder.Services.AddScoped<IDailyWorkService, DailyWorkService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ITeamLeadService, TeamLeadService>();
builder.Services.AddScoped<IWorkCategoryService, WorkCategoryService>();
builder.Services.AddScoped<IInitiativeService, InitiativeService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IKpiService, KpiService>();
builder.Services.AddScoped<IChangeNoteService, ChangeNoteService>();
builder.Services.AddScoped<IChangeNoteMailer, ChangeNoteMailer>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<GraphMailOptions>(builder.Configuration.GetSection("Email:Graph"));
builder.Services.AddHttpClient("graph");
builder.Services.AddSingleton<SmtpEmailSender>();
builder.Services.AddSingleton<IGraphMailbox, GraphMailbox>();
builder.Services.AddSingleton<IEmailSender, RoutingEmailSender>();
builder.Services.AddScoped<PlanReminderCatalog>();
builder.Services.AddScoped<IPlanReminderAdminService, PlanReminderAdminService>();
builder.Services.AddHostedService<DailyReminderService>();
builder.Services.AddHostedService<PlanReminderService>();
builder.Services.AddHostedService<TeamMailDispatcher>();

// In production the web app is served by this same site, so only listed origins need CORS.
// Development also allows the local network so the Vite dev server can be opened from another PC.
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
var allowLanOrigins = builder.Environment.IsDevelopment();
builder.Services.AddCors(options => options.AddPolicy("frontend", policy =>
    policy.SetIsOriginAllowed(origin => IsFrontendOrigin(origin, origins, allowLanOrigins))
        .AllowAnyHeader()
        .AllowAnyMethod()));

builder.Services.AddOpenApi();

var app = builder.Build();
var graphMailbox = app.Services.GetRequiredService<IGraphMailbox>();
var mailOptions = app.Services.GetRequiredService<IOptions<EmailOptions>>().Value;
if (graphMailbox.IsConfigured)
    app.Logger.LogInformation("Outlook Graph is configured for {Sender}.", graphMailbox.Sender);
else if (mailOptions.CanSend)
    app.Logger.LogWarning("Outlook Graph is not configured ({Readiness}). Plan reminders will use SMTP. The API will keep running.", graphMailbox.Readiness);
else
    app.Logger.LogWarning("Outlook Graph is not configured ({Readiness}) and SMTP is not ready. Set Email:Graph or Email host, username, password, and FromAddress. The API will keep running.", graphMailbox.Readiness);
var microsoftLogin = app.Services.GetRequiredService<IOptions<MicrosoftLoginOptions>>().Value;
if (MicrosoftLoginRules.IsReady(microsoftLogin))
    app.Logger.LogInformation("Sign in with Microsoft is enabled.");
else if (microsoftLogin.Enabled)
    app.Logger.LogWarning("Sign in with Microsoft is turned on, but TenantId or ClientId is missing. The button will explain that until both are set.");
if (signingKey.Generated)
    app.Logger.LogWarning("No Jwt:Key is set, so a temporary sign-in key was made for this run. Everyone signs in again after a restart. Set Jwt:Key in appsettings.Development.local.json to keep sessions.");

app.UseForwardedHeaders();
app.UseMiddleware<ExceptionMiddleware>();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
// index.html is checked with the server on every visit, so an update reaches people straight away.
// Files under /assets have the build hash in their names and never change, so browsers may keep them for a year.
var webFiles = new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        var headers = context.Context.Response.Headers;
        if (context.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            headers.CacheControl = "no-cache";
        else if (context.Context.Request.Path.StartsWithSegments("/assets"))
            headers.CacheControl = "public, max-age=31536000, immutable";
    }
};
app.UseDefaultFiles();
app.UseStaticFiles(webFiles);
app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// For monitoring and the install script: is the site up, and can it reach the database?
app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Json(new { status = "database unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

// The built web app lives in wwwroot. Any page address that is not an API call or a file gets index.html,
// so links such as /attendance/reports open directly. Unknown /api addresses still return 404, and so do missing files (nonfile), which also lets the static file middleware serve real ones.
if (File.Exists(Path.Combine(app.Environment.WebRootPath ?? "", "index.html")))
    app.MapFallbackToFile("{*path:nonfile:regex(^(?!api/).*$)}", "index.html", webFiles);

var designTime = AppDomain.CurrentDomain.GetAssemblies()
    .Any(assembly => assembly.GetName().Name == "Microsoft.EntityFrameworkCore.Design");
if (!designTime)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db, app.Environment.IsDevelopment() || app.Configuration.GetValue("Seed:Enabled", false));
    var firstAdmin = await DbSeeder.EnsureFirstAdminAsync(db,
        app.Configuration["Bootstrap:AdminEmail"], app.Configuration["Bootstrap:AdminName"], app.Configuration["Bootstrap:AdminPassword"]);
    if (firstAdmin is not null) app.Logger.LogWarning("{FirstAdmin}", firstAdmin);
}

app.Run();

static bool IsFrontendOrigin(string origin, string[] configured, bool allowLan)
{
    if (configured.Contains(origin, StringComparer.OrdinalIgnoreCase)) return true;
    if (!allowLan) return false;
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
    if (uri.Scheme is not "http" and not "https") return false;

    var host = uri.IdnHost;
    if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host is "127.0.0.1" or "::1")
        return true;
    if (!IPAddress.TryParse(host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
        return !host.Contains('.');

    var bytes = ip.GetAddressBytes();
    return bytes[0] == 10
        || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
        || (bytes[0] == 192 && bytes[1] == 168);
}
