using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Amichiamoci.Tests.Support;

/// <summary>Keeps everything that the app writes to its console log.</summary>
public sealed class LogCollector : ILoggerProvider, ILogger
{
    private readonly ConcurrentQueue<string> lines = new();

    public string Text => string.Join('\n', lines);

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel level) => true;

    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format) =>
        lines.Enqueue($"{level}: {format(state, error)} {error}");

    public void Dispose()
    {
    }
}
