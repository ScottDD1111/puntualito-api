using System.IdentityModel.Tokens.Jwt;
using System.Security.Authentication;
using System.Security.Claims;
using System.Text;
using CleanArchitecture.Application.Common;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Settings;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CleanArchitecture.Infrastructure.Services.Common;

public class UriService(
    IOptions<JwtSettings> jwtOptions
    ) : IUriService
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(jwtOptions.Value.SecretKey
                                                          ?? throw new InvalidOperationException(
                                                              "Missing Jwt:SecretKey configuration"));
    private readonly JwtSecurityTokenHandler _handler = new();
    public Uri Build(Dictionary<string, object> parameters, string path)
    {
        
        var claims = new List<Claim>();

        foreach (var parameter in parameters)
        {
            if(parameter.Value.ToString() == null) continue;
            claims.Add(new Claim(parameter.Key, parameter.Value.ToString()!));
        }
        
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddHours(24),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(_key),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var token = _handler.CreateToken(descriptor);
        var jwt = _handler.WriteToken(token);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(jwt));

        return new Uri($"{path}/{encoded}");
    }

    public ClaimsPrincipal ValidateToken(string encodedToken)
    {
        var jwt = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(_key)
        };

        return _handler.ValidateToken(jwt, parameters, out _) ?? throw new AuthenticationException("Invalid or expired token");
    }
}
