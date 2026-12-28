using My_Life_Admin.Models;
using My_Life_Admin.Services;

namespace My_Life_Admin.Endpoints;

public static class AuthEndpoints
{
    public const string ResetUnavailableError = "Password reset by email is not set up.";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", LoginAsync).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.PolicyName);
        app.MapPost("/api/auth/register", RegisterAsync).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.PolicyName);
        app.MapPost("/api/auth/forgot-password", ForgotPasswordAsync).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.PolicyName);
        app.MapPost("/api/auth/reset-password", ResetPasswordAsync).AllowAnonymous().RequireRateLimiting(AuthRateLimiting.PolicyName);
        app.MapGet("/api/auth/registration", GetRegistrationInfo).AllowAnonymous();
        return app;
    }

    public static async Task<IResult> GetRegistrationInfo(IAppSettingsStore settingsStore)
    {
        var mode = (await settingsStore.GetAsync()).Registration;
        return TypedResults.Ok(new RegistrationInfoResponse(
            CodeRequired: mode == RegistrationMode.Code,
            Closed: mode == RegistrationMode.Closed));
    }

    // Answers the same whether or not the account exists.
    public static async Task<IResult> ForgotPasswordAsync(
        ForgotPasswordRequest request, IPasswordResetService passwordResetService)
    {
        if (!passwordResetService.IsAvailable)
        {
            return TypedResults.Json(
                new ErrorResponse(ResetUnavailableError),
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        await passwordResetService.RequestAsync(request.Email);
        return TypedResults.Accepted((string?)null);
    }

    public static async Task<IResult> ResetPasswordAsync(
        ResetPasswordRequest request, IPasswordResetService passwordResetService)
    {
        var error = await passwordResetService.ResetAsync(request.Token, request.NewPassword);

        return error is null
            ? TypedResults.NoContent()
            : TypedResults.BadRequest(new ErrorResponse(error));
    }

    public static async Task<IResult> RegisterAsync(RegisterRequest request, IRegisterService registerService)
    {
        var result = await registerService.RegisterAsync(
            request.Name, request.Email, request.Password, request.Code);

        if (result.Succeeded && result.User is { } user)
        {
            return TypedResults.Json(
                new RegisterResponse(user.Id, user.Name, user.Email),
                statusCode: StatusCodes.Status201Created);
        }

        var error = new ErrorResponse(result.Message ?? "Registration failed.");

        return result.Error == RegisterError.EmailAlreadyExists
            ? TypedResults.Json(error, statusCode: StatusCodes.Status409Conflict)
            : TypedResults.BadRequest(error);
    }

    public static async Task<IResult> LoginAsync(LoginRequest request, ILoginService loginService, ITokenService tokenService)
    {
        var result = await loginService.LoginAsync(request.Email, request.Password);

        if (result.Succeeded && result.User is { } user)
        {
            var token = tokenService.CreateToken(user);
            return TypedResults.Ok(new LoginResponse(user.Id, user.Name, user.Email, token));
        }

        var error = new ErrorResponse(result.Error ?? LoginService.InvalidCredentialsError);

        return result.Error == LoginService.MissingCredentialsError
            ? TypedResults.BadRequest(error)
            : TypedResults.Json(error, statusCode: StatusCodes.Status401Unauthorized);
    }
}
