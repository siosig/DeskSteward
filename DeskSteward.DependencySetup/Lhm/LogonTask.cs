using System.IO;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

/// <summary>The Task Scheduler definition that starts LibreHardwareMonitor at logon.</summary>
internal static class LogonTask
{
    private const string LocalSystemSid = "S-1-5-18";
    private const string HighestAvailable = "HighestAvailable";
    private const string InteractiveToken = "InteractiveToken";
    private const string Unlimited = "PT0S";
    private const string True = "true";
    private const string False = "false";

    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    public static bool Meets(XDocument task, SessionUser user, string executablePath)
    {
        var root = task.Root;
        var settings = root?.Element(Ns + "Settings");
        var principal = root?.Element(Ns + "Principals")?.Element(Ns + "Principal");

        return IsEnabled(settings)
            && LogonTriggers(task).Any(trigger => IsEnabled(trigger) && Covers(trigger, user))
            && Commands(task).Any(command => SamePath(command.Value, executablePath))
            && RunsAsRequired(principal, user)
            && (user.TaskAccount != TaskAccount.LocalSystem || RunsOnly(task, executablePath))
            && Value(settings, "ExecutionTimeLimit") == Unlimited
            && IsFalse(Value(settings, "DisallowStartIfOnBatteries"))
            && IsFalse(Value(settings, "StopIfGoingOnBatteries"));
    }

    public static bool BelongsTo(XDocument task, SessionUser user)
    {
        var id = Value(task.Root?.Element(Ns + "Principals")?.Element(Ns + "Principal"), "UserId");
        return id == LocalSystemSid || IsUser(id, user);
    }

    /// <summary>The task already starts its program with the target user's administrator rights.</summary>
    public static bool RunsElevatedFor(XDocument task, SessionUser user) =>
        user.TaskAccount == TaskAccount.InteractiveUser
        && RunsAsRequired(task.Root?.Element(Ns + "Principals")?.Element(Ns + "Principal"), user);

    public static string? GetExecutablePath(XDocument task) =>
        Commands(task).FirstOrDefault() is { } command ? Normalize(command.Value) : null;

    public static XDocument Create(SessionUser user, string executablePath)
    {
        var principal = new XElement(Ns + "Principal", new XAttribute("id", "Author"));
        SetPrincipal(principal, user);

        return new XDocument(
            new XDeclaration("1.0", "UTF-16", null),
            new XElement(Ns + "Task",
                new XAttribute("version", "1.2"),
                new XElement(Ns + "RegistrationInfo",
                    new XElement(Ns + "Description", "Starts LibreHardwareMonitor for DeskSteward.")),
                new XElement(Ns + "Triggers", NewTrigger(user)),
                new XElement(Ns + "Principals", principal),
                new XElement(Ns + "Settings",
                    new XElement(Ns + "MultipleInstancesPolicy", "IgnoreNew"),
                    new XElement(Ns + "DisallowStartIfOnBatteries", False),
                    new XElement(Ns + "StopIfGoingOnBatteries", False),
                    new XElement(Ns + "ExecutionTimeLimit", Unlimited),
                    new XElement(Ns + "Enabled", True)),
                new XElement(Ns + "Actions",
                    new XAttribute("Context", "Author"),
                    new XElement(Ns + "Exec",
                        new XElement(Ns + "Command", executablePath),
                        new XElement(Ns + "WorkingDirectory", Path.GetDirectoryName(executablePath))))));
    }

    public static XDocument WithRequired(XDocument task, SessionUser user, string executablePath)
    {
        // Never carry user-authored content into a task that gains privileges: its other actions
        // (or a security descriptor) would then run, or stay editable, above the author's level.
        var current = task.Root?.Element(Ns + "Principals")?.Element(Ns + "Principal");
        if (user.TaskAccount == TaskAccount.LocalSystem || !RunsAsRequired(current, user))
        {
            return Create(user, executablePath);
        }

        var result = new XDocument(task);
        var root = result.Root!;
        var settings = Child(root, "Settings");

        if (!IsEnabled(settings))
        {
            settings.SetElementValue(Ns + "Enabled", True);
        }

        settings.SetElementValue(Ns + "ExecutionTimeLimit", Unlimited);
        settings.SetElementValue(Ns + "DisallowStartIfOnBatteries", False);
        settings.SetElementValue(Ns + "StopIfGoingOnBatteries", False);

        RequireTrigger(result, root, user);

        if (!Commands(result).Any(command => SamePath(command.Value, executablePath)))
        {
            var exec = Child(Child(root, "Actions"), "Exec");
            if (exec.Element(Ns + "Command") is { } command)
            {
                command.Value = executablePath;
                exec.Element(Ns + "WorkingDirectory")?.SetValue(Path.GetDirectoryName(executablePath)!);
            }
            else
            {
                // The schema orders Command before the other Exec elements.
                exec.AddFirst(new XElement(Ns + "Command", executablePath));
            }
        }

        return result;
    }

    private static void RequireTrigger(XDocument task, XElement root, SessionUser user)
    {
        var own = LogonTriggers(task).Where(trigger => Covers(trigger, user)).ToList();
        if (own.Any(IsEnabled))
        {
            return;
        }

        if (own.Count == 0)
        {
            Child(root, "Triggers").Add(NewTrigger(user));
        }
        else
        {
            own[0].SetElementValue(Ns + "Enabled", True);
        }
    }

    private static XElement NewTrigger(SessionUser user) =>
        new(Ns + "LogonTrigger",
            new XElement(Ns + "Enabled", True),
            new XElement(Ns + "UserId", user.Sid));

    private static void SetPrincipal(XElement principal, SessionUser user)
    {
        principal.Element(Ns + "GroupId")?.Remove();
        if (user.TaskAccount == TaskAccount.LocalSystem)
        {
            principal.Element(Ns + "LogonType")?.Remove();
            principal.SetElementValue(Ns + "UserId", LocalSystemSid);
            return;
        }

        principal.SetElementValue(Ns + "UserId", user.Sid);
        principal.SetElementValue(Ns + "LogonType", InteractiveToken);
        principal.SetElementValue(Ns + "RunLevel", HighestAvailable);
    }

    // A SYSTEM task must do nothing but start the expected executable.
    private static bool RunsOnly(XDocument task, string executablePath)
    {
        var actions = task.Root?.Element(Ns + "Actions")?.Elements().ToList();
        return actions is [var exec]
            && exec.Name == Ns + "Exec"
            && exec.Element(Ns + "Arguments") is null
            && (Value(exec, "WorkingDirectory") is not { } folder
                || SamePath(folder, Path.GetDirectoryName(executablePath)!));
    }

    private static bool RunsAsRequired(XElement? principal, SessionUser user)
    {
        var id = Value(principal, "UserId");
        return user.TaskAccount == TaskAccount.LocalSystem
            ? id == LocalSystemSid
            : IsUser(id, user) && Value(principal, "RunLevel") == HighestAvailable;
    }

    private static IEnumerable<XElement> LogonTriggers(XDocument task) =>
        task.Root?.Element(Ns + "Triggers")?.Elements(Ns + "LogonTrigger") ?? [];

    private static IEnumerable<XElement> Commands(XDocument task) =>
        task.Root?.Element(Ns + "Actions")?.Elements(Ns + "Exec").Elements(Ns + "Command") ?? [];

    private static bool Covers(XElement trigger, SessionUser user) =>
        Value(trigger, "UserId") is not { } id || IsUser(id, user);

    private static bool IsUser(string? id, SessionUser user) =>
        string.Equals(id, user.Sid, StringComparison.OrdinalIgnoreCase)
        || string.Equals(id, user.AccountName, StringComparison.OrdinalIgnoreCase);

    // Both the task and its triggers are enabled unless stated otherwise.
    private static bool IsEnabled(XElement? parent) => !IsFalse(Value(parent, "Enabled"));

    private static bool IsFalse(string? value) => value?.Trim() is False or "0";

    private static string? Value(XElement? parent, string name) => parent?.Element(Ns + name)?.Value;

    private static XElement Child(XElement parent, string name)
    {
        if (parent.Element(Ns + name) is not { } child)
        {
            child = new XElement(Ns + name);
            parent.Add(child);
        }

        return child;
    }

    private static string Normalize(string path) => Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));

    private static bool SamePath(string command, string executablePath) =>
        string.Equals(Normalize(command), Normalize(executablePath), StringComparison.OrdinalIgnoreCase);
}
