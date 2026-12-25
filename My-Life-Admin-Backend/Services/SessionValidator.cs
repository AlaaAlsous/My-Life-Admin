using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public class SessionValidator(IUserRepository userRepository, IOptions<JwtOptions> jwtOptions) : ISessionValidator
{
    public async Task<bool> IsValidAsync(ClaimsPrincipal? principal)
    {
        if (!int.TryParse(
                principal?.FindFirstValue(ClaimTypes.NameIdentifier),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var userId))
        {
            return false;
        }

        return PasswordStamp.Matches(
            principal.FindFirstValue(PasswordStamp.ClaimType),
            await userRepository.GetPasswordHashAsync(userId),
            jwtOptions.Value.SigningKey);
    }
}
