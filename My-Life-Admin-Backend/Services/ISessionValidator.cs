using System.Security.Claims;

namespace My_Life_Admin.Services;

public interface ISessionValidator
{
    Task<bool> IsValidAsync(ClaimsPrincipal? principal);
}
