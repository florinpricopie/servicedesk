using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ServiceDesk.Application.Features.Auth.Models;
using ServiceDesk.Tests.Support;
using Xunit;

namespace ServiceDesk.Tests.Features.Auth;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class AuthenticationApiTests(PostgresApiFixture fixture)
{
    [Theory]
    [InlineData("Client")]
    [InlineData("Agent")]
    public async Task Login_normalizes_email_and_the_token_restores_the_correct_user(string role)
    {
        var user = await fixture.CreateUserAsync(role);
        using var anonymous = fixture.AnonymousClient();
        var loginTime = DateTime.UtcNow;
        using var login = await anonymous.PostAsJsonAsync("/api/auth/login", new
        {
            email = $"  {user.Email.ToUpperInvariant()}  ", password = PostgresApiFixture.Password
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var session = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(session);
        Assert.Equal(user.Id, session.User.Id);
        Assert.Equal(user.Email, session.User.Email);
        Assert.Equal(role, session.User.Role);
        Assert.Equal(3, session.User.Credits);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(session.Token);
        Assert.Equal("HS256", jwt.Header.Alg);
        Assert.Equal("ServiceDesk", jwt.Issuer);
        Assert.Equal("ServiceDesk.Client", Assert.Single(jwt.Audiences));
        Assert.InRange(jwt.ValidTo, loginTime.AddHours(8).AddSeconds(-5), DateTime.UtcNow.AddHours(8).AddSeconds(5));

        // A new client represents a browser restoring the previously issued token.
        using var restored = fixture.AnonymousClient();
        restored.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        using var me = await restored.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var meJson = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "credits", "email", "id", "name", "role" },
            meJson.RootElement.EnumerateObject().Select(property => property.Name).Order().ToArray());
        Assert.Equal(session.User, meJson.RootElement.Deserialize<UserDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        using var billing = await restored.GetAsync("/api/billing/status");
        Assert.Equal(role == "Client" ? HttpStatusCode.OK : HttpStatusCode.Forbidden, billing.StatusCode);
    }

    [Fact]
    public async Task Invalid_credentials_and_missing_or_invalid_tokens_are_unauthorized()
    {
        var user = await fixture.CreateUserAsync("Client");
        using var client = fixture.AnonymousClient();
        foreach (var credentials in new (string? Email, string? Password)[]
        {
            (null, PostgresApiFixture.Password),
            ("  ", PostgresApiFixture.Password),
            (user.Email, null),
            (user.Email, ""),
            (user.Email, "wrong-password"),
            ("unknown@example.invalid", PostgresApiFixture.Password)
        })
        {
            using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = credentials.Email, password = credentials.Password });
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        }

        using var missing = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        using var invalid = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        using var protectedTickets = await client.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.Unauthorized, protectedTickets.StatusCode);
    }

    [Fact]
    public async Task Valid_token_for_a_deleted_user_is_rejected_by_me()
    {
        var user = await fixture.CreateUserAsync("Client");
        using var client = await fixture.ClientForAsync(user);
        await fixture.DeleteUserAsync(user.Id);
        using var response = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed record AuthResponse(string Token, UserDto User);
}
