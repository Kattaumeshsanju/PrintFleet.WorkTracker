using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using PrintFleet.WorkTracker.Api.Data;
using PrintFleet.WorkTracker.Api.DTOs;
using PrintFleet.WorkTracker.Api.Models;

namespace PrintFleet.WorkTracker.Api.Services;

public interface IMicrosoftIdTokenValidator
{
    Task<ClaimsPrincipal> ValidateAsync(string idToken, CancellationToken ct);
}

public class MicrosoftIdTokenValidator : IMicrosoftIdTokenValidator
{
    private readonly IOptions<MicrosoftLoginOptions> _options;
    private readonly object _gate = new();
    private ConfigurationManager<OpenIdConnectConfiguration>? _configuration;
    private string _tenant = "";

    public MicrosoftIdTokenValidator(IOptions<MicrosoftLoginOptions> options) => _options = options;

    public async Task<ClaimsPrincipal> ValidateAsync(string idToken, CancellationToken ct)
    {
        var options = _options.Value;
        var configuration = Configuration(options.TenantId.Trim());
        var metadata = await configuration.GetConfigurationAsync(ct);
        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var result = await handler.ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = metadata.Issuer,
            ValidateAudience = true,
            ValidAudience = options.ClientId.Trim(),
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = metadata.SigningKeys,
            ClockSkew = TimeSpan.FromMinutes(2)
        });
        if (!result.IsValid || result.ClaimsIdentity is null)
            throw result.Exception ?? new SecurityTokenException("Microsoft identity token was rejected.");
        return new ClaimsPrincipal(result.ClaimsIdentity);
    }

    private ConfigurationManager<OpenIdConnectConfiguration> Configuration(string tenant)
    {
        lock (_gate)
        {
            if (_configuration is null || !string.Equals(_tenant, tenant, StringComparison.OrdinalIgnoreCase))
            {
                _tenant = tenant;
                _configuration = new ConfigurationManager<OpenIdConnectConfiguration>(
                    $"https://login.microsoftonline.com/{tenant}/v2.0/.well-known/openid-configuration",
                    new OpenIdConnectConfigurationRetriever());
            }
            return _configuration;
        }
    }
}

public interface IMicrosoftLoginService
{
    MicrosoftLoginConfigDto PublicConfig();
    Task<LoginResponse> LoginAsync(string idToken, CancellationToken ct);
}

public class MicrosoftLoginService : IMicrosoftLoginService
{
    private readonly AppDbContext _db;
    private readonly IAuthService _auth;
    private readonly IMicrosoftIdTokenValidator _tokens;
    private readonly IOptions<MicrosoftLoginOptions> _options;
    private readonly ILogger<MicrosoftLoginService> _logger;

    public MicrosoftLoginService(AppDbContext db, IAuthService auth, IMicrosoftIdTokenValidator tokens, IOptions<MicrosoftLoginOptions> options, ILogger<MicrosoftLoginService> logger)
    {
        _db = db;
        _auth = auth;
        _tokens = tokens;
        _options = options;
        _logger = logger;
    }

    public MicrosoftLoginConfigDto PublicConfig()
    {
        var options = _options.Value;
        var ready = MicrosoftLoginRules.IsReady(options);
        return new MicrosoftLoginConfigDto
        {
            Enabled = ready,
            TenantId = ready ? options.TenantId.Trim() : "",
            ClientId = ready ? options.ClientId.Trim() : ""
        };
    }

    public async Task<LoginResponse> LoginAsync(string idToken, CancellationToken ct)
    {
        var options = _options.Value;
        if (!MicrosoftLoginRules.IsReady(options))
            throw new AppException("Sign in with Microsoft is not configured yet.");

        ClaimsPrincipal principal;
        try
        {
            principal = await _tokens.ValidateAsync(idToken, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Rejected a Microsoft sign-in token.");
            throw new AppException("Microsoft sign-in could not be verified.", StatusCodes.Status401Unauthorized);
        }

        var tenant = principal.FindFirst("tid")?.Value;
        if (!string.Equals(tenant, options.TenantId.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new AppException("That Microsoft account is outside this company.", StatusCodes.Status401Unauthorized);

        var emails = MicrosoftLoginRules.AccountEmails(principal.Claims);
        if (emails.Count == 0)
            throw new AppException("Microsoft did not share a work email for this account.", StatusCodes.Status401Unauthorized);

        var user = await _db.Users.Include(x => x.Department).FirstOrDefaultAsync(x => emails.Contains(x.Email) && x.IsActive, ct);
        if (user is null)
        {
            _logger.LogWarning("Microsoft sign-in for {Email} has no active WorkTracker account.", emails[0]);
            throw new AppException("This Microsoft account is not on the WorkTracker team. Ask an admin to add that email.", StatusCodes.Status401Unauthorized);
        }

        _logger.LogInformation("User {Email} signed in with Microsoft", user.Email);
        return await _auth.CreateSessionAsync(user, ct);
    }
}
