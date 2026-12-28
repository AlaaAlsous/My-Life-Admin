using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;

namespace My_Life_Admin.Services;

public class RegisterService(
    IUserRepository userRepository,
    IInviteRepository inviteRepository,
    IAppSettingsStore settingsStore,
    IPasswordHasher<User> passwordHasher,
    IOptions<RegistrationOptions> registrationOptions) : IRegisterService
{
    public const int MaxNameLength = 200;
    public const int MaxEmailLength = 256;
    public const int MinPasswordLength = 8;

    public const string NameRequiredError = "Name is required.";
    public const string NameTooLongError = "Name is too long.";
    public const string InvalidEmailError = "A valid email address is required.";
    public const string PasswordTooShortError = "Password must be at least 8 characters.";
    public const string ClosedError = "New accounts are closed right now.";
    public const string InvalidCodeError = "The invite code is not correct.";
    public const string EmailTakenError = "Email is already registered.";

    public async Task<RegisterResult> RegisterAsync(string name, string email, string password, string? code = null)
    {
        var mode = (await settingsStore.GetAsync()).Registration;

        if (mode is not (RegistrationMode.Open or RegistrationMode.Code))
        {
            return Invalid(ClosedError);
        }

        byte[]? inviteHash = null;

        if (mode == RegistrationMode.Code && !IsSharedCode(code))
        {
            inviteHash = InviteCode.Hash(code ?? string.Empty);

            if (!await inviteRepository.IsUsableAsync(inviteHash))
            {
                return Invalid(InvalidCodeError);
            }
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Invalid(NameRequiredError);
        }

        if (name.Trim().Length > MaxNameLength)
        {
            return Invalid(NameTooLongError);
        }

        if (!IsValidEmail(email))
        {
            return Invalid(InvalidEmailError);
        }

        if (password is null || password.Length < MinPasswordLength)
        {
            return Invalid(PasswordTooShortError);
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();

        if (await userRepository.ExistsByEmailAsync(normalizedEmail))
        {
            return RegisterResult.Failure(RegisterError.EmailAlreadyExists, EmailTakenError);
        }

        var user = new User { Name = name.Trim(), Email = normalizedEmail };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        if (inviteHash is null)
        {
            await userRepository.AddUserAsync(user);
        }
        else if (!await inviteRepository.TryAddUserAsync(user, inviteHash))
        {
            return Invalid(InvalidCodeError);
        }

        return RegisterResult.Success(user);
    }

    private static RegisterResult Invalid(string message) =>
        RegisterResult.Failure(RegisterError.InvalidInput, message);

    private bool IsSharedCode(string? code) =>
        registrationOptions.Value.CodeRequired &&
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(code?.Trim() ?? string.Empty),
            Encoding.UTF8.GetBytes(registrationOptions.Value.Code!.Trim()));

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var trimmed = email.Trim();

        return trimmed.Length <= MaxEmailLength
            && MailAddress.TryCreate(trimmed, out var address)
            && address.Address == trimmed;
    }
}
