using System.Collections.Immutable;
using System.Text;

namespace DeskSteward.DependencySetup;

internal enum ItemStatus { Ready, Changed, Warning, Failed }

/// <summary>Outcome of one dependency. Remedy is required for Warning and Failed.</summary>
internal sealed record ItemResult(string Item, ItemStatus Status, string Detail, string? Remedy = null);

internal sealed record DependencyReport(ImmutableArray<ItemResult> Items)
{
    public bool HasFailure => Items.Any(i => i.Status == ItemStatus.Failed);

    public bool NeedsAttention => Items.Any(i => i.Status is ItemStatus.Warning or ItemStatus.Failed);

    public string ToDialogText(string logPath)
    {
        var text = new StringBuilder();
        text.AppendLine(HasFailure
            ? "Setup could not finish these items:"
            : "Setup finished, but these items need attention:");
        text.AppendLine();
        foreach (var item in Items.Where(i => i.Status is ItemStatus.Warning or ItemStatus.Failed))
        {
            text.Append("- ").Append(item.Item).Append(": ").AppendLine(item.Detail);
            text.Append("  What to do: ").AppendLine(item.Remedy);
        }

        text.AppendLine();
        if (HasFailure)
        {
            text.AppendLine("Then run DeskSteward Setup again. Finished items are kept.");
        }

        text.Append("Log: ").Append(logPath);
        return text.ToString();
    }
}
