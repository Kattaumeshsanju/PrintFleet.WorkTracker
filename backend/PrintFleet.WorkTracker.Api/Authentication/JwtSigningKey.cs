using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace PrintFleet.WorkTracker.Api.Authentication;

/// <summary>The key that signs and checks sign-in tokens. Never committed to source control.</summary>
public sealed class JwtSigningKey
{
    public const int MinimumLength = 32;

    public JwtSigningKey(string value, bool generated)
    {
        Value = value;
        Generated = generated;
        SecurityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(value));
    }

    public string Value { get; }

    /// <summary>True when no key was configured and a temporary one was made for development.</summary>
    public bool Generated { get; }

    public SymmetricSecurityKey SecurityKey { get; }

    /// <summary>
    /// Development without a key gets a random one for this run, so everyone signs in again after a restart.
    /// Any other environment must set Jwt:Key to at least 32 characters, and the old committed DEV_ONLY key is refused.
    /// </summary>
    public static JwtSigningKey Resolve(string? configured, bool isDevelopment)
    {
        var key = configured?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            if (!isDevelopment)
                throw new InvalidOperationException("Set Jwt__Key (at least 32 random characters) in appsettings.Production.local.json or an environment variable before starting WorkTracker.");
            return new JwtSigningKey(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)), generated: true);
        }

        if (key.Contains("DEV_ONLY", StringComparison.Ordinal))
            throw new InvalidOperationException("The DEV_ONLY sign-in key was published in the repository. Replace Jwt:Key with a new random value.");
        if (key.Length < MinimumLength)
            throw new InvalidOperationException($"Jwt:Key must be at least {MinimumLength} characters.");
        return new JwtSigningKey(key, generated: false);
    }
}
