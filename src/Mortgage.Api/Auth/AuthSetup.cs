using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Mortgage.Api.Auth;

public static class AuthSetup
{
    public static IServiceCollection AddApiAuthentication(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        // Read here rather than through IOptions because the bearer setup needs the key straight away.
        var auth = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();

        // Development makes a new key on each start, so none is stored in the repository. Tokens stop working on a restart.
        if (string.IsNullOrWhiteSpace(auth.SigningKey) && environment.IsDevelopment())
            auth = new AuthOptions
            {
                Issuer = auth.Issuer,
                Audience = auth.Audience,
                SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            };

        if (string.IsNullOrWhiteSpace(auth.SigningKey))
            throw new InvalidOperationException("Auth:SigningKey is not configured");

        // HS256 needs a key of at least 256 bits (32 bytes); a shorter one would fail later, on the first request.
        if (Encoding.UTF8.GetByteCount(auth.SigningKey) < 32)
            throw new InvalidOperationException("Auth:SigningKey must be at least 32 bytes (256 bits) for HS256");

        services.AddSingleton(auth);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Trade-off: one shared symmetric key; production validates Entra ID tokens against its JWKS, with no secret to hold.
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = auth.Issuer,
                    ValidateAudience = true,
                    ValidAudience = auth.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(auth.SigningKey)),
                    // ClockSkew is left at its default of 5 minutes, which tolerates small clock
                    // differences between whoever issues a token and the API.
                };
            });
        services.AddAuthorization();
        return services;
    }
}
