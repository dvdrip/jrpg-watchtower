using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using JrpgWatchtower.Application.DTOs;
using JrpgWatchtower.Application.Interfaces;
using JrpgWatchtower.Infrastructure;
using JrpgWatchtower.Infrastructure.NewsSources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JrpgWatchtower.UnitTests.NewsSources;

public class FeedDownloadTests
{
    private const int MaxFeedBytes = 10 * 1024 * 1024;

    private const string Feed =
        """
        <rss version="2.0"><channel><title>t</title><link>https://a.test</link><description>d</description>
        <item><title>News</title><link>https://a.test/news</link></item></channel></rss>
        """;

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    public async Task LocalAddressesAreBlockedByDefault(string host)
    {
        await using var server = new LocalServer(IPAddress.Loopback, Response("200 OK", Feed));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => RetrieveAsync($"http://{host}:{server.Port}/feed", policy: null));

        Assert.Equal(0, server.Connections);
    }

    [Fact]
    public async Task RedirectToAnAllowedAddressIsFollowed()
    {
        await using var target = new LocalServer(IPAddress.Loopback, Response("200 OK", Feed));
        await using var server = new LocalServer(IPAddress.Loopback, Redirect(target.Url));

        Assert.Single(await RetrieveAsync(server.Url, new OnlyAddress(IPAddress.Loopback)));
    }

    [Fact]
    public async Task RedirectToABlockedAddressIsNotFollowed()
    {
        await using var target = new LocalServer(IPAddress.Parse("127.0.0.2"), Response("200 OK", Feed));
        await using var server = new LocalServer(IPAddress.Loopback, Redirect(target.Url));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => RetrieveAsync(server.Url, new OnlyAddress(IPAddress.Loopback)));

        Assert.True(server.Connections > 0);
        Assert.Equal(0, target.Connections);
    }

    [Fact]
    public async Task RedirectToAnotherSchemeIsNotFollowed()
    {
        await using var target = new LocalServer(IPAddress.Loopback, Response("200 OK", Feed));
        await using var server = new LocalServer(
            IPAddress.Loopback,
            Redirect(target.Url.Replace("http://", "ws://")));

        await Assert.ThrowsAnyAsync<Exception>(
            () => RetrieveAsync(server.Url, new OnlyAddress(IPAddress.Loopback)));

        Assert.True(server.Connections > 0);
        Assert.Equal(0, target.Connections);
    }

    [Theory]
    [InlineData("ws")]
    [InlineData("ftp")]
    [InlineData("file")]
    public async Task OnlyHttpFeedUrlsAreRequested(string scheme)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => RetrieveAsync($"{scheme}://127.0.0.1/feed", new OnlyAddress(IPAddress.Loopback)));
    }

    [Fact]
    public async Task ProxyIsNotUsed()
    {
        await using var services = BuildServices(policy: null);
        var handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler("NewsFeeds");
        while (handler is DelegatingHandler { InnerHandler: { } inner })
        {
            handler = inner;
        }

        Assert.False(Assert.IsType<SocketsHttpHandler>(handler).UseProxy);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FeedOfExactlyTheMaximumSizeIsRead(bool compressed)
    {
        await using var server = new LocalServer(
            IPAddress.Loopback,
            Response("200 OK", Feed.PadRight(MaxFeedBytes), compressed));

        Assert.Single(await RetrieveAsync(server.Url, new OnlyAddress(IPAddress.Loopback)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FeedOverTheMaximumSizeFailsWithoutARetry(bool compressed)
    {
        await using var server = new LocalServer(
            IPAddress.Loopback,
            Response("200 OK", Feed.PadRight(MaxFeedBytes + 1), compressed));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => RetrieveAsync(server.Url, new OnlyAddress(IPAddress.Loopback)));

        Assert.Equal(1, server.Connections);
    }

    [Fact]
    public async Task ConnectionDroppedMidDownloadIsRetried()
    {
        var complete = Response("200 OK", Feed);
        await using var server = new LocalServer(IPAddress.Loopback, complete[..^20], complete);

        Assert.Single(await RetrieveAsync(server.Url, new OnlyAddress(IPAddress.Loopback)));

        Assert.Equal(2, server.Connections);
    }

    [Fact]
    public async Task StalledDownloadTimesOut()
    {
        var response = Response("200 OK", Feed);
        await using var server = new LocalServer(IPAddress.Loopback, response[..^20]) { KeepOpen = true };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => RetrieveAsync(
                    server.Url,
                    new OnlyAddress(IPAddress.Loopback),
                    timeout: TimeSpan.FromMilliseconds(500))
                .WaitAsync(TimeSpan.FromSeconds(30)));

        Assert.Equal(3, server.Connections);
    }

    private static async Task<IReadOnlyCollection<DiscoveredNewsDto>> RetrieveAsync(
        string url,
        IFeedAddressPolicy? policy,
        TimeSpan? timeout = null)
    {
        await using var services = BuildServices(policy, timeout);
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INewsSourceProvider>()
            .RetrieveAsync(Guid.NewGuid(), url);
    }

    private static ServiceProvider BuildServices(IFeedAddressPolicy? policy, TimeSpan? timeout = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:JrpgWatchtower", "Server=unused.invalid")])
            .Build();
        var services = new ServiceCollection().AddLogging().AddInfrastructure(configuration);
        if (policy is not null)
        {
            services.AddSingleton(policy);
        }

        if (timeout is { } value)
        {
            services.AddHttpClient("NewsFeeds", client => client.Timeout = value);
        }

        return services.BuildServiceProvider();
    }

    private static byte[] Redirect(string location) =>
        Encoding.ASCII.GetBytes(
            $"HTTP/1.1 302 Found\r\nLocation: {location}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

    private static byte[] Response(string status, string body, bool compressed = false)
    {
        var content = Encoding.UTF8.GetBytes(body);
        if (compressed)
        {
            using var buffer = new MemoryStream();
            using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest))
            {
                gzip.Write(content);
            }

            content = buffer.ToArray();
        }

        var encoding = compressed ? "Content-Encoding: gzip\r\n" : string.Empty;
        var headers = $"HTTP/1.1 {status}\r\n{encoding}Content-Length: {content.Length}\r\nConnection: close\r\n\r\n";
        return [.. Encoding.ASCII.GetBytes(headers), .. content];
    }

    private sealed class OnlyAddress(IPAddress allowed) : IFeedAddressPolicy
    {
        public bool IsAllowed(IPAddress address) => address.Equals(allowed);
    }

    // Sends one raw response per connection and repeats the last one.
    private sealed class LocalServer : IAsyncDisposable
    {
        private readonly TcpListener listener;
        private readonly byte[][] responses;
        private readonly CancellationTokenSource stop = new();
        private readonly Task loop;
        private int connections;

        public LocalServer(IPAddress address, params byte[][] responses)
        {
            this.responses = responses;
            listener = new TcpListener(address, 0);
            listener.Start();
            loop = AcceptAsync();
        }

        public bool KeepOpen { get; init; }
        public int Connections => Volatile.Read(ref connections);
        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
        public string Url => $"http://{listener.LocalEndpoint}/feed";

        public async ValueTask DisposeAsync()
        {
            await stop.CancelAsync();
            await loop;
            listener.Stop();
            stop.Dispose();
        }

        private async Task AcceptAsync()
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using var client = await listener.AcceptTcpClientAsync(stop.Token);
                    var index = Interlocked.Increment(ref connections) - 1;
                    var stream = client.GetStream();
                    var request = new byte[8192];
                    var length = 0;
                    while (!request.AsSpan(0, length).EndsWith("\r\n\r\n"u8))
                    {
                        var read = await stream.ReadAsync(request.AsMemory(length), stop.Token);
                        if (read == 0)
                        {
                            break;
                        }

                        length += read;
                    }

                    await stream.WriteAsync(responses[Math.Min(index, responses.Length - 1)], stop.Token);
                    client.Client.Shutdown(KeepOpen ? SocketShutdown.Receive : SocketShutdown.Send);
                    if (KeepOpen)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), stop.Token);
                    }
                }
                catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException)
                {
                }
            }
        }
    }
}
