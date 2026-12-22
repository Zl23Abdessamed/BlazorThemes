using System.Collections.Concurrent;
using BlazorThemes.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace BlazorThemes.Tests.Fakes;

internal sealed class FakeJsRuntime : IJSRuntime
{
    private TaskCompletionSource<IJSObjectReference>? _pendingImport;

    public FakeJsModule Module { get; } = new();
    public Exception? ImportFailure { get; set; }

    public void PauseImport()
    {
        _pendingImport = new TaskCompletionSource<IJSObjectReference>(
            TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void CompleteImport()
    {
        _pendingImport?.TrySetResult(Module);
    }

    public void FailImport(Exception exception)
    {
        _pendingImport?.TrySetException(exception);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(
        string identifier,
        CancellationToken cancellationToken,
        object?[]? args)
    {
        if (identifier != "import")
        {
            return ValueTask.FromException<TValue>(
                new InvalidOperationException($"Unexpected JS runtime call: {identifier}"));
        }

        if (ImportFailure is not null)
        {
            return ValueTask.FromException<TValue>(ImportFailure);
        }

        return _pendingImport is null
            ? ValueTask.FromResult((TValue)(object)Module)
            : AwaitImport<TValue>(_pendingImport.Task, cancellationToken);
    }

    private static async ValueTask<TValue> AwaitImport<TValue>(
        Task<IJSObjectReference> importTask,
        CancellationToken cancellationToken)
        => (TValue)(object)await importTask.WaitAsync(cancellationToken);
}

internal sealed class FakeJsModule : IJSObjectReference
{
    private readonly TaskCompletionSource<ThemeState> _pendingInitialization =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<JsInvocation> Invocations { get; } = [];
    public ThemeState InitialState { get; set; } = new()
    {
        Themes = ["light", "dark", "auto"]
    };
    public Exception? InitializationFailure { get; set; }
    public bool PauseInitialization { get; set; }
    public int DestroyCount { get; private set; }
    public int DisposeCount { get; private set; }

    public void CompleteInitialization(ThemeState? state = null)
        => _pendingInitialization.TrySetResult(state ?? InitialState);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public async ValueTask<TValue> InvokeAsync<TValue>(
        string identifier,
        CancellationToken cancellationToken,
        object?[]? args)
    {
        args ??= [];
        Invocations.Add(new JsInvocation(identifier, args));

        object? result;
        switch (identifier)
        {
            case "init":
                if (InitializationFailure is not null)
                {
                    throw InitializationFailure;
                }

                result = PauseInitialization
                    ? await _pendingInitialization.Task.WaitAsync(cancellationToken)
                    : InitialState;
                break;
            case "subscribe":
            case "subscribeToSystemTheme":
                result = new FakeJsSubscription();
                break;
            case "setTheme":
                var theme = (string)args[0]!;
                result = new ThemeState
                {
                    Theme = theme,
                    ResolvedTheme = theme,
                    SystemTheme = InitialState.SystemTheme,
                    Themes = InitialState.Themes.ToArray(),
                    CustomThemes = InitialState.CustomThemes.ToArray()
                };
                break;
            case "destroy":
                DestroyCount++;
                result = null;
                break;
            default:
                throw new InvalidOperationException($"Unexpected JS module call: {identifier}");
        }

        if (result is TValue typedResult)
        {
            return typedResult;
        }

        if (result is null && default(TValue) is null)
        {
            return default!;
        }

        throw new InvalidOperationException(
            $"Cannot return {result?.GetType().Name ?? "null"} from JS module call {identifier} as {typeof(TValue).Name}.");
    }

    public ValueTask DisposeAsync()
    {
        DisposeCount++;
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakeJsSubscription : IJSObjectReference
{
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(
        string identifier,
        CancellationToken cancellationToken,
        object?[]? args)
        => ValueTask.FromResult(default(TValue)!);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed record JsInvocation(string Identifier, object?[] Arguments);

internal sealed class RecordingLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName, Entries);

    public void Dispose()
    {
    }

    internal sealed class RecordingLogger(
        string categoryName,
        ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            entries.Enqueue(new LogEntry(
                categoryName,
                logLevel,
                formatter(state, exception),
                exception));
        }
    }
}

internal sealed record LogEntry(
    string CategoryName,
    LogLevel Level,
    string Message,
    Exception? Exception);
