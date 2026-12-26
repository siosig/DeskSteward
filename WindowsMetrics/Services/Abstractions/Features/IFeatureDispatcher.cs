namespace WindowsMetrics.Services.Abstractions.Features;

public interface IFeatureDispatcher
{
    void Post(Action action);

    Task InvokeAsync(Action action);

    Task<T> InvokeAsync<T>(Func<T> func);
}
