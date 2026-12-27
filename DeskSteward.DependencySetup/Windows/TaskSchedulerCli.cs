using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

/// <summary>Reads and changes scheduled tasks with schtasks.exe.</summary>
internal sealed class TaskSchedulerCli(SetupFolders folders) : ITaskScheduler
{
    private const string SchTasks = "schtasks.exe";

    // Ask the scheduler, not the files under System32\Tasks: any user can create files there, so a
    // planted definition could otherwise pass as an existing elevated task.
    public XDocument? Read(string name)
    {
        if (SystemCommand.TryReadOutput(SchTasks, "/Query", "/TN", name, "/XML") is not { } output)
        {
            return null;
        }

        // The output is in the OEM code page although its declaration says UTF-16.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var text = Encoding.GetEncoding((int)NativeMethods.GetOEMCP()).GetString(output);
        try
        {
            return XDocument.Parse(text.Trim());
        }
        catch (XmlException e)
        {
            throw new DependencySetupException(
                $"The scheduled task '{name}' could not be read.", SetupRemedies.CheckLog, e);
        }
    }

    public void Register(string name, XDocument definition)
    {
        Directory.CreateDirectory(folders.LogFolder);
        var xmlPath = Path.Combine(folders.LogFolder, $"task-{Guid.NewGuid():N}.xml");
        try
        {
            // The writer's encoding also becomes the declared one.
            using (var writer = new StreamWriter(xmlPath, append: false, Encoding.Unicode))
            {
                definition.Save(writer);
            }

            // Recreating instead of overwriting drops the old security descriptor. A file that is
            // not a registered task is removed too, so its owner keeps no access to the new one.
            if (Read(name) is not null)
            {
                SystemCommand.Run(SchTasks, "/Delete", "/TN", name, "/F");
            }
            else
            {
                File.Delete(Path.Combine(Environment.SystemDirectory, "Tasks", name));
            }

            SystemCommand.Run(SchTasks, "/Create", "/TN", name, "/XML", xmlPath, "/F");
        }
        finally
        {
            File.Delete(xmlPath);
        }
    }

    public void Run(string name) => SystemCommand.Run(SchTasks, "/Run", "/TN", name);
}
