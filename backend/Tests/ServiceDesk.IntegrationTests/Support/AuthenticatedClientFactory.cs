using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ServiceDesk.IntegrationTests.Support;

internal static class AuthenticatedClientFactory
{
    public static async Task<HttpClient> ClientForAsync(this WebApplicationFactory<Program> application, PostgresApiFixture.TestUser user)
    {
        var client = application.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        try
        {
            using var response = await client.PostAsJsonAsync("/api/auth/login",
                new { email = user.Email, password = PostgresApiFixture.Password });
            response.EnsureSuccessStatusCode();
            var session = await response.Content.ReadFromJsonAsync<LoginResponse>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.Token);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private sealed record LoginResponse(string Token);
}
