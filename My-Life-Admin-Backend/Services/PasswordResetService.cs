using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public class PasswordResetService(
    IUserRepository userRepository,
    IPasswordHasher<User> passwordHasher,
    IPasswordResetMailer mailer,
    IOptions<JwtOptions> jwtOptions) : IPasswordResetService
{
    public const string InvalidLinkError = "The link is no longer valid. Ask for a new one.";

    // Differs from the audience of sessions, so a reset link never works as a login or the other way around.
    public const string Audience = "MyLifeAdmin.PasswordReset";

    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(30);

    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    public bool IsAvailable => mailer.IsAvailable;

    public async Task RequestAsync(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var user = await userRepository.GetByEmailAsync(email.Trim().ToLowerInvariant());
        if (user is not null)
        {
            mailer.Send(user.Id, user.Email, CreateToken(user));
        }
    }

    public async Task<string?> ResetAsync(string? token, string? newPassword)
    {
        if (ReadToken(token) is not { } principal ||
            !int.TryParse(
                principal.FindFirstValue(ClaimTypes.NameIdentifier),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var userId))
        {
            return InvalidLinkError;
        }

        var currentHash = await userRepository.GetPasswordHashAsync(userId);
        if (currentHash is null ||
            !PasswordStamp.Matches(
                principal.FindFirstValue(PasswordStamp.ClaimType), currentHash, _jwtOptions.SigningKey))
        {
            return InvalidLinkError;
        }

        if (newPassword is null || newPassword.Length < RegisterService.MinPasswordLength)
        {
            return RegisterService.PasswordTooShortError;
        }

        var newHash = passwordHasher.HashPassword(new User { Id = userId }, newPassword);

        return await userRepository.TryReplacePasswordHashAsync(userId, currentHash, newHash)
            ? null
            : InvalidLinkError;
    }

    private string CreateToken(User user)
    {
        var now = DateTime.UtcNow;

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: Audience,
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new Claim(PasswordStamp.ClaimType, PasswordStamp.Create(user.PasswordHash, _jwtOptions.SigningKey))
            ],
            notBefore: now,
            expires: now.Add(LinkLifetime),
            signingCredentials: new SigningCredentials(CreateKey(), SecurityAlgorithms.HmacSha256)));
    }

    private ClaimsPrincipal? ReadToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            return new JwtSecurityTokenHandler().ValidateToken(
                token,
                new TokenValidationParameters
                {
                    ValidIssuer = _jwtOptions.Issuer,
                    ValidAudience = Audience,
                    IssuerSigningKey = CreateKey(),
                    ClockSkew = TimeSpan.Zero
                },
                out _);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
        {
            return null;
        }
    }

    private SymmetricSecurityKey CreateKey() => new(Encoding.UTF8.GetBytes(_jwtOptions.SigningKey));
}
