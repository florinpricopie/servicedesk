using System.Text.Json;
using Xunit;

namespace ServiceDesk.IntegrationTests.Contracts;

internal static class JsonContract
{
    internal static void Fields(JsonElement item, params string[] names) =>
        Assert.Equal(names.Order(), item.EnumerateObject().Select(field => field.Name).Order());
}
