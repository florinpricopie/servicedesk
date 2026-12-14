using System.Threading.Channels;

namespace ServiceDesk.IntegrationTests.Support;

internal static class SignalRTestSupport
{
    public static async Task<T> ReceiveAsync<T>(Channel<T> channel) =>
        await channel.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
}
