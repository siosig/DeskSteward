using WindowsMetrics.Models;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Services.Sensors;

namespace WindowsMetrics.Services.Parsing.Domains;

internal sealed class BoardTemperatureParser
{
    public HardwareTemperatures Current { get; private set; } = new();

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        if (metrics.HasMetric("lhm_motherboard_temperature_celsius") || metrics.HasMetric("lhm_motherboard_fan_rpm"))
            Current = HardwareSensorSelector.SelectBoard(metrics);
    }
}
