using System.Windows.Threading;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.Infrastructure.Threading;

public sealed class WpfUiDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public Task InvokeAsync(Action action) => dispatcher.InvokeAsync(action).Task;
}
