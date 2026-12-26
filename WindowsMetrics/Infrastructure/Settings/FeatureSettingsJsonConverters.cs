using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Infrastructure.Settings;

/// <summary>
/// Writes <c>double</c> in the shortest round-trippable form that always includes a decimal point
/// (34.0 stays "34.0").
/// </summary>
internal sealed class DoubleWithPointConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetDouble();

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        => writer.WriteRawValue(FormatDouble(value), skipInputValidation: true);

    internal static string FormatDouble(double value)
    {
        string formatted = value.ToString(CultureInfo.InvariantCulture);
        if (!formatted.Contains('.') && !formatted.Contains('E') && !formatted.Contains('e'))
        {
            formatted += ".0";
        }
        return formatted;
    }
}

/// <summary>
/// <see cref="LogLevel"/> as a string. Reading ignores case and accepts "warning" and "err";
/// anything else becomes Warn.
/// </summary>
internal sealed class LogLevelConverter : JsonConverter<LogLevel>
{
    public override LogLevel Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return LogLevel.Warn;
        }

        return reader.GetString()?.ToUpperInvariant() switch
        {
            "TRACE" => LogLevel.Trace,
            "DEBUG" => LogLevel.Debug,
            "INFO" => LogLevel.Info,
            "WARN" or "WARNING" => LogLevel.Warn,
            "ERROR" or "ERR" => LogLevel.Error,
            "CRITICAL" => LogLevel.Critical,
            _ => LogLevel.Warn,
        };
    }

    public override void Write(Utf8JsonWriter writer, LogLevel value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            LogLevel.Trace => "trace",
            LogLevel.Debug => "debug",
            LogLevel.Info => "info",
            LogLevel.Warn => "warn",
            LogLevel.Error => "error",
            LogLevel.Critical => "critical",
            _ => "warn",
        });
}

/// <summary>
/// <see cref="PriorityLevel"/> as a case-sensitive string. The numbers 0-5 are also read; anything else becomes Normal.
/// </summary>
internal sealed class PriorityLevelConverter : JsonConverter<PriorityLevel>
{
    public override PriorityLevel Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() switch
            {
                "Idle" => PriorityLevel.Idle,
                "BelowNormal" => PriorityLevel.BelowNormal,
                "Normal" => PriorityLevel.Normal,
                "AboveNormal" => PriorityLevel.AboveNormal,
                "High" => PriorityLevel.High,
                "Realtime" => PriorityLevel.Realtime,
                _ => PriorityLevel.Normal,
            };
        }
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int v) && v is >= 0 and <= 5)
        {
            return (PriorityLevel)v;
        }
        reader.Skip();
        return PriorityLevel.Normal;
    }

    public override void Write(Utf8JsonWriter writer, PriorityLevel value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            PriorityLevel.Idle => "Idle",
            PriorityLevel.BelowNormal => "BelowNormal",
            PriorityLevel.Normal => "Normal",
            PriorityLevel.AboveNormal => "AboveNormal",
            PriorityLevel.High => "High",
            PriorityLevel.Realtime => "Realtime",
            _ => "Normal",
        });
}

/// <summary>
/// <see cref="HookMode"/> as a string. Reading ignores case and accepts "lowlevel"; anything else becomes Auto.
/// </summary>
internal sealed class HookModeConverter : JsonConverter<HookMode>
{
    public override HookMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return HookMode.Auto;
        }

        return reader.GetString()?.ToUpperInvariant() switch
        {
            "NONE" => HookMode.None,
            "LOW_LEVEL" or "LOWLEVEL" => HookMode.LowLevel,
            "SYSTEM" => HookMode.SystemHotKey,
            _ => HookMode.Auto,
        };
    }

    public override void Write(Utf8JsonWriter writer, HookMode value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            HookMode.None => "none",
            HookMode.LowLevel => "low_level",
            HookMode.SystemHotKey => "system",
            _ => "auto",
        });
}

/// <summary><see cref="WindowShowState"/> as a string. Reading ignores case; anything else becomes Normal.</summary>
internal sealed class WindowShowStateConverter : JsonConverter<WindowShowState>
{
    public override WindowShowState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return WindowShowState.Normal;
        }

        return reader.GetString()?.ToUpperInvariant() switch
        {
            "MAXIMIZED" => WindowShowState.Maximized,
            "MINIMIZED" => WindowShowState.Minimized,
            _ => WindowShowState.Normal,
        };
    }

    public override void Write(Utf8JsonWriter writer, WindowShowState value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            WindowShowState.Maximized => "maximized",
            WindowShowState.Minimized => "minimized",
            _ => "normal",
        });
}

/// <summary>
/// <see cref="BackgroundImagePosition"/> as an object. A value that is incomplete or of the wrong type is read as
/// null (not moved) instead of failing the whole document.
/// </summary>
internal sealed class BackgroundImagePositionConverter : JsonConverter<BackgroundImagePosition?>
{
    public override BackgroundImagePosition? Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartObject)
        {
            reader.Skip();
            return null;
        }

        using var document = JsonDocument.ParseValue(ref reader);
        JsonElement element = document.RootElement;

        string? monitorId = ReadString(element, "monitorId");
        bool anchorOk = TryParseAnchor(ReadString(element, "anchor"), out BackgroundImageAnchor anchor);
        bool offsetXOk = TryReadDouble(element, "offsetX", out double offsetX);
        bool offsetYOk = TryReadDouble(element, "offsetY", out double offsetY);

        if (monitorId is null || !anchorOk || !offsetXOk || !offsetYOk)
        {
            return null;
        }

        return new BackgroundImagePosition(monitorId, anchor, offsetX, offsetY);
    }

    public override void Write(Utf8JsonWriter writer, BackgroundImagePosition? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        writer.WriteString("monitorId", value.MonitorId);
        writer.WriteString("anchor", AnchorToText(value.Anchor));
        WriteDoubleWithPoint(writer, "offsetX", value.OffsetX);
        WriteDoubleWithPoint(writer, "offsetY", value.OffsetY);
        writer.WriteEndObject();
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static bool TryReadDouble(JsonElement element, string name, out double value)
    {
        value = 0.0;
        return element.TryGetProperty(name, out JsonElement property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetDouble(out value);
    }

    private static bool TryParseAnchor(string? text, out BackgroundImageAnchor anchor)
    {
        BackgroundImageAnchor? parsed = text?.ToUpperInvariant() switch
        {
            "TOPLEFT" => BackgroundImageAnchor.TopLeft,
            "TOPRIGHT" => BackgroundImageAnchor.TopRight,
            "BOTTOMLEFT" => BackgroundImageAnchor.BottomLeft,
            "BOTTOMRIGHT" => BackgroundImageAnchor.BottomRight,
            _ => null,
        };
        anchor = parsed ?? BackgroundImageAnchor.TopLeft;
        return parsed is not null;
    }

    private static string AnchorToText(BackgroundImageAnchor anchor) => anchor switch
    {
        BackgroundImageAnchor.TopRight => "topRight",
        BackgroundImageAnchor.BottomLeft => "bottomLeft",
        BackgroundImageAnchor.BottomRight => "bottomRight",
        _ => "topLeft",
    };

    private static void WriteDoubleWithPoint(Utf8JsonWriter writer, string propertyName, double value)
    {
        writer.WritePropertyName(propertyName);
        writer.WriteRawValue(DoubleWithPointConverter.FormatDouble(value), skipInputValidation: true);
    }
}
