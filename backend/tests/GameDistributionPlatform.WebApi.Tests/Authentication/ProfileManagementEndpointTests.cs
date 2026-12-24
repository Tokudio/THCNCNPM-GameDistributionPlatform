using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.WebApi.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameDistributionPlatform.WebApi.Tests.Authentication;

public sealed class ProfileManagementEndpointTests : IDisposable
{
    private const string ProfileUrl = "/api/v1/auth/profile";
    private const string ChangePasswordUrl = "/api/v1/auth/change-password";
    private const string LoginUrl = "/api/v1/auth/login";
    private const string MeUrl = "/api/v1/auth/me";
    private readonly CustomWebApplicationFactory _factory = new();

    [Fact]
    public async Task ProfileAndChangePasswordRequireAuthentication()
    {
        using var anonymous = _factory.CreateClient();

        using var profileResponse = await anonymous.PutAsJsonAsync(ProfileUrl, new UpdateProfileRequest { DisplayName = "Valid Name" });
        Assert.Equal(HttpStatusCode.Unauthorized, profileResponse.StatusCode);

        using var passwordResponse = await anonymous.PostAsJsonAsync(ChangePasswordUrl, new ChangePasswordRequest
        {
            CurrentPassword = "OldPassword!1",
            NewPassword = "NewPassword!2"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, passwordResponse.StatusCode);
    }

    [Fact]
    public async Task UpdateProfileValidatesLengthUpdatesDisplayNameAndReturnsFreshJwt()
    {
        var (client, _, _) = await CreateAndSignInUserAsync("Initial Player");

        using var tooShort = await client.PutAsJsonAsync(ProfileUrl, new UpdateProfileRequest { DisplayName = "A" });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);

        using var tooLong = await client.PutAsJsonAsync(ProfileUrl, new UpdateProfileRequest { DisplayName = new string('B', 51) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        using var valid = await client.PutAsJsonAsync(ProfileUrl, new UpdateProfileRequest { DisplayName = "  GameVault Hero  " });
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        var payload = await valid.Content.ReadFromJsonAsync<ProfileSessionResponse>();
        Assert.NotNull(payload);
        Assert.Equal("GameVault Hero", payload.User.DisplayName);
        Assert.False(string.IsNullOrWhiteSpace(payload.Token.AccessToken));
        Assert.Contains("Cập nhật", payload.Message);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", payload.Token.AccessToken);
        using var meResponse = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var me = await meResponse.Content.ReadFromJsonAsync<UserInfoResponse>();
        Assert.Equal("GameVault Hero", me?.DisplayName);
    }

    [Fact]
    public async Task ChangePasswordValidatesCurrentPasswordAndKeepsSessionAuthenticated()
    {
        const string initialPassword = "InitialPass!123";
        const string newPassword = "UpdatedPass!456";
        var (client, email, _) = await CreateAndSignInUserAsync("Security Tester", initialPassword);

        using var wrongCurrent = await client.PostAsJsonAsync(ChangePasswordUrl, new ChangePasswordRequest
        {
            CurrentPassword = "WrongPassword!999",
            NewPassword = newPassword
        });
        Assert.Equal(HttpStatusCode.BadRequest, wrongCurrent.StatusCode);
        var wrongProblem = await wrongCurrent.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Contains("Mật khẩu hiện tại không đúng", wrongProblem?.Detail);

        using var weakNew = await client.PostAsJsonAsync(ChangePasswordUrl, new ChangePasswordRequest
        {
            CurrentPassword = initialPassword,
            NewPassword = "weak"
        });
        Assert.Equal(HttpStatusCode.BadRequest, weakNew.StatusCode);

        using var sameAsCurrent = await client.PostAsJsonAsync(ChangePasswordUrl, new ChangePasswordRequest
        {
            CurrentPassword = initialPassword,
            NewPassword = initialPassword
        });
        Assert.Equal(HttpStatusCode.BadRequest, sameAsCurrent.StatusCode);

        using var changed = await client.PostAsJsonAsync(ChangePasswordUrl, new ChangePasswordRequest
        {
            CurrentPassword = initialPassword,
            NewPassword = newPassword
        });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var payload = await changed.Content.ReadFromJsonAsync<ProfileSessionResponse>();
        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.Token.AccessToken));
        Assert.Contains("Đổi mật khẩu thành công", payload.Message);

        // Fresh token works immediately without 401
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", payload.Token.AccessToken);
        using var meResponse = await client.GetAsync(MeUrl);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        // Old password is rejected and new password works on login
        using var loginClient = _factory.CreateClient();
        using var oldLogin = await loginClient.PostAsJsonAsync(LoginUrl, new LoginRequest
        {
            Email = email,
            Password = initialPassword
        });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        using var newLogin = await loginClient.PostAsJsonAsync(LoginUrl, new LoginRequest
        {
            Email = email,
            Password = newPassword
        });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    public void Dispose() => _factory.Dispose();

    private async Task<(HttpClient Client, string Email, string Password)> CreateAndSignInUserAsync(
        string displayName,
        string password = "ProfileFixture!123")
    {
        var client = _factory.CreateClient();
        var email = $"profile-{Guid.NewGuid():N}@example.com";
        using (var scope = _factory.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, DisplayName = displayName, IsActive = true };
            Assert.True((await manager.CreateAsync(user, password)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(user, SeedConstants.AppRoles.User)).Succeeded);
        }

        using var login = await client.PostAsJsonAsync(LoginUrl, new LoginRequest { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(credentials);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        return (client, email, password);
    }
}

