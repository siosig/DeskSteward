using System.Windows.Threading;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Infrastructure.Threading;

public sealed class WpfUiDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public Task InvokeAsync(Action action) => dispatcher.InvokeAsync(action).Task;
}
