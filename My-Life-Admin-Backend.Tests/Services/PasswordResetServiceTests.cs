using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using My_Life_Admin.Data;
using My_Life_Admin.Models;
using My_Life_Admin.Options;
using My_Life_Admin.Repositories;
using My_Life_Admin.Services;

namespace MyLife_Admin.Tests.Services;

public class PasswordResetServiceTests : IDisposable
{
    private const string Email = "anna@example.com";
    private const string OldPassword = "OldPassword1!";
    private const string NewPassword = "NewPassword2!";

    private static readonly IOptions<JwtOptions> JwtOptions = Options.Create(new JwtOptions
    {
        Issuer = "MyLifeAdmin.Api",
        Audience = "MyLifeAdmin.Frontend",
        ExpiresMinutes = 30,
        SigningKey = "super-secret-signing-key-please-change"
    });

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ApplicationDbContext _db;
    private readonly UserRepository _repository;
    private readonly PasswordHasher<User> _hasher = new();
    private readonly FakeMailer _mailer = new();
    private readonly PasswordResetService _service;
    private readonly User _user;

    public PasswordResetServiceTests()
    {
        _connection.Open();
        _db = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        _user = new User { Name = "Anna", Email = Email };
        _user.PasswordHash = _hasher.HashPassword(_user, OldPassword);
        _db.Users.Add(_user);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();

        _repository = new UserRepository(_db);
        _service = new PasswordResetService(_repository, _hasher, _mailer, JwtOptions);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task ResetAsync_ValidLink_ChangesPassword()
    {
        await _service.RequestAsync($"  {Email.ToUpperInvariant()} ");

        Assert.Null(await _service.ResetAsync(_mailer.Token, NewPassword));

        Assert.True(await CanLogInAsync(NewPassword));
        Assert.False(await CanLogInAsync(OldPassword));
    }

    [Fact]
    public async Task ResetAsync_SameLinkTwice_FailsTheSecondTime()
    {
        await _service.RequestAsync(Email);
        await _service.ResetAsync(_mailer.Token, NewPassword);

        Assert.Equal(PasswordResetService.InvalidLinkError, await _service.ResetAsync(_mailer.Token, "Another3!Pass"));
        Assert.True(await CanLogInAsync(NewPassword));
    }

    [Fact]
    public async Task ResetAsync_ShortPassword_KeepsLinkAndOldPassword()
    {
        await _service.RequestAsync(Email);

        Assert.Equal(RegisterService.PasswordTooShortError, await _service.ResetAsync(_mailer.Token, "short"));
        Assert.True(await CanLogInAsync(OldPassword));
        Assert.Null(await _service.ResetAsync(_mailer.Token, NewPassword));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    [InlineData("a.b.c")]
    public async Task ResetAsync_BrokenLink_ReturnsError(string? token)
    {
        Assert.Equal(PasswordResetService.InvalidLinkError, await _service.ResetAsync(token, NewPassword));
    }

    [Fact]
    public async Task ResetAsync_SessionToken_ReturnsError()
    {
        var session = new TokenService(JwtOptions).CreateToken(_user);

        Assert.Equal(PasswordResetService.InvalidLinkError, await _service.ResetAsync(session, NewPassword));
        Assert.True(await CanLogInAsync(OldPassword));
    }

    [Fact]
    public async Task ResetAsync_ExpiredLink_ReturnsError()
    {
        var options = JwtOptions.Value;
        var token = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            options.Issuer,
            PasswordResetService.Audience,
            [
                new Claim(ClaimTypes.NameIdentifier, _user.Id.ToString()),
                new Claim(PasswordStamp.ClaimType, PasswordStamp.Create(_user.PasswordHash, options.SigningKey))
            ],
            DateTime.UtcNow.AddMinutes(-31),
            DateTime.UtcNow.AddMinutes(-1),
            new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)), SecurityAlgorithms.HmacSha256)));

        Assert.Equal(PasswordResetService.InvalidLinkError, await _service.ResetAsync(token, NewPassword));
    }

    [Fact]
    public async Task ResetAsync_DeletedAccount_ReturnsError()
    {
        await _service.RequestAsync(Email);
        await _db.Users.ExecuteDeleteAsync();

        Assert.Equal(PasswordResetService.InvalidLinkError, await _service.ResetAsync(_mailer.Token, NewPassword));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("unknown@example.com")]
    public async Task RequestAsync_UnknownEmail_SendsNothing(string? email)
    {
        await _service.RequestAsync(email);

        Assert.Null(_mailer.Token);
    }

    [Fact]
    public async Task SessionValidator_EndsSessionWhenPasswordChanges()
    {
        var validator = new SessionValidator(_repository, JwtOptions);
        var session = Principal(new TokenService(JwtOptions).CreateToken(_user));

        Assert.True(await validator.IsValidAsync(session));

        await _service.RequestAsync(Email);
        await _service.ResetAsync(_mailer.Token, NewPassword);

        Assert.False(await validator.IsValidAsync(session));
    }

    [Fact]
    public async Task SessionValidator_TokenWithoutStamp_IsNotValid()
    {
        var validator = new SessionValidator(_repository, JwtOptions);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, _user.Id.ToString())]));

        Assert.False(await validator.IsValidAsync(principal));
        Assert.False(await validator.IsValidAsync(null));
    }

    private static ClaimsPrincipal Principal(string token) =>
        new(new ClaimsIdentity(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims));

    private async Task<bool> CanLogInAsync(string password)
    {
        _db.ChangeTracker.Clear();
        var result = await new LoginService(_repository, _hasher).LoginAsync(Email, password);
        return result.Succeeded;
    }

    private sealed class FakeMailer : IPasswordResetMailer
    {
        public string? Token { get; private set; }
        public bool IsAvailable => true;

        public void Send(int userId, string email, string token) => Token = token;
    }
}
