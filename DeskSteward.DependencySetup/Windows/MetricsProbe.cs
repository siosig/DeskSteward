using System.Net;
using System.Net.NetworkInformation;

namespace DeskSteward.DependencySetup;

internal sealed class MetricsProbe : IMetricsProbe
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    public async Task<bool> WaitForAsync(Uri url, string expectedText, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // The endpoints are on loopback, so a configured proxy must not be involved.
        using HttpClientHandler handler = new() { UseProxy = false };
        using HttpClient client = new(handler);
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);

        try
        {
            while (true)
            {
                try
                {
                    using HttpResponseMessage response = await client.GetAsync(url, deadline.Token);
                    if (response.StatusCode == HttpStatusCode.OK
                        && (await response.Content.ReadAsStringAsync(deadline.Token))
                            .Contains(expectedText, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
                catch (HttpRequestException)
                {
                    // Not listening yet; retry until the deadline.
                }

                await Task.Delay(PollInterval, deadline.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    public bool IsPortInUse(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => endpoint.Port == port);
}
