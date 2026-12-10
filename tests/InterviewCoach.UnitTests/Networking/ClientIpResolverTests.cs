using System.Net;
using InterviewCoach.Api.Networking;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.UnitTests.Networking;

public sealed class ClientIpResolverTests
{
    [Fact]
    public void Trust_on_uses_cf_connecting_ip()
    {
        var context = Context(("CF-Connecting-IP", "203.0.113.9"));

        var ip = ClientIpResolver.Resolve(context, trustCfConnectingIp: true, new CapturingLogger());

        Assert.Equal("203.0.113.9", ip);
    }

    [Fact]
    public void Trust_off_uses_remote_ip()
    {
        var context = Context(("CF-Connecting-IP", "203.0.113.9"));

        var ip = ClientIpResolver.Resolve(context, trustCfConnectingIp: false, new CapturingLogger());

        Assert.Equal("198.51.100.7", ip);
    }

    [Fact]
    public void Trust_on_without_header_uses_remote_ip_and_warns_once()
    {
        var logger = new CapturingLogger();

        var ip = ClientIpResolver.Resolve(Context(), trustCfConnectingIp: true, logger);

        Assert.Equal("198.51.100.7", ip);
        Assert.Single(logger.Levels);
        Assert.Equal(LogLevel.Warning, logger.Levels[0]);
    }

    [Fact]
    public void X_forwarded_for_is_ignored_when_trusting_cf_connecting_ip()
    {
        var context = Context(
            ("X-Forwarded-For", "10.0.0.1"),
            ("CF-Connecting-IP", "203.0.113.9"));

        var ip = ClientIpResolver.Resolve(context, trustCfConnectingIp: true, new CapturingLogger());

        Assert.Equal("203.0.113.9", ip);
    }

    [Fact]
    public void X_forwarded_for_is_ignored_when_not_trusting_cf_connecting_ip()
    {
        var context = Context(("X-Forwarded-For", "10.0.0.1"));

        var ip = ClientIpResolver.Resolve(context, trustCfConnectingIp: false, new CapturingLogger());

        Assert.Equal("198.51.100.7", ip);
    }

    private static DefaultHttpContext Context(params (string Name, string Value)[] headers)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.7");
        foreach (var (name, value) in headers)
        {
            context.Request.Headers[name] = value;
        }

        return context;
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }
}
