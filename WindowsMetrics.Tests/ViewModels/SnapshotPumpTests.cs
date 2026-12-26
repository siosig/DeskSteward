using Microsoft.Extensions.Logging;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Services;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class SnapshotPumpTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly MetricsChannel _channel = new();
    private readonly ControlledDispatcher _dispatcher = new();
    private readonly RecordingLogger _logger = new();

    private SnapshotPump CreatePump() => new(_channel, _dispatcher, _logger);

    private Task<TaskCompletionSource> NextInvocationAsync() =>
        _dispatcher.Invocations.Reader.ReadAsync(TestContext.Current.CancellationToken)
            .AsTask().WaitAsync(Timeout, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Start_PreviousApplyPending_DoesNotApplyNext()
    {
        var applied = new List<MetricsSnapshot>();
        var first = new MetricsSnapshot();
        var second = new MetricsSnapshot();
        using var pump = CreatePump();
        _channel.Writer.TryWrite(first);
        _channel.Writer.TryWrite(second);

        pump.Start(applied.Add);
        var firstInvocation = await NextInvocationAsync();

        Assert.False(_dispatcher.Invocations.Reader.TryPeek(out _));
        Assert.Same(first, Assert.Single(applied));

        firstInvocation.SetResult();
        await NextInvocationAsync();

        Assert.Same(second, applied[1]);
    }

    [Fact]
    public async Task Start_ApplyThrows_LogsOneErrorAndStops()
    {
        using var pump = CreatePump();
        _channel.Writer.TryWrite(new MetricsSnapshot());
        _channel.Writer.TryWrite(new MetricsSnapshot());

        pump.Start(_ => throw new InvalidOperationException("boom"));
        await pump.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal(LogLevel.Error, Assert.Single(_logger.Levels));
        Assert.True(_channel.Reader.TryRead(out _));
    }

    [Fact]
    public async Task Dispose_WhileWaiting_StopsWithoutLogging()
    {
        var pump = CreatePump();
        pump.Start(_ => { });

        pump.Dispose();
        await pump.Completion.WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Empty(_logger.Levels);
    }

    [Fact]
    public void Start_CalledTwice_Throws()
    {
        using var pump = CreatePump();
        pump.Start(_ => { });

        Assert.Throws<InvalidOperationException>(() => pump.Start(_ => { }));
    }

    /// <summary>Runs the action at once but leaves completion to the test.</summary>
    private sealed class ControlledDispatcher : IUiDispatcher
    {
        public System.Threading.Channels.Channel<TaskCompletionSource> Invocations { get; } =
            System.Threading.Channels.Channel.CreateUnbounded<TaskCompletionSource>();

        public Task InvokeAsync(Action action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                action();
            }
            catch (InvalidOperationException ex)
            {
                completion.SetException(ex);
            }

            Invocations.Writer.TryWrite(completion);
            return completion.Task;
        }
    }

    private sealed class RecordingLogger : ILogger<SnapshotPump>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }
}
