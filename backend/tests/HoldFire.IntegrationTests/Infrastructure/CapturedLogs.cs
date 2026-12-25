using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace HoldFire.IntegrationTests.Infrastructure;

public sealed record CapturedLog(
    EventId Event,
    string Text);

/// <summary>
/// Keeps every log line the host writes, at every level, so a test can check what is and is not in them. The text
/// includes the exception, as a real sink's would.
/// </summary>
public sealed class CapturedLogs : ILoggerProvider
{
    public ConcurrentQueue<CapturedLog> Lines { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(Lines);

    public void Dispose()
    {
    }

    private sealed class Logger(ConcurrentQueue<CapturedLog> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            lines.Enqueue(new CapturedLog(eventId, $"{formatter(state, exception)} {exception}"));
    }
}
