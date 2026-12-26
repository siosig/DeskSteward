using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Xml.Linq;

namespace DeskSteward.Tests.Support;

[CollectionDefinition(Name)]
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "Follows the naming of xUnit collection definitions.")]
public sealed class WpfCollection : ICollectionFixture<WpfFixture>
{
    public const string Name = "Wpf";
}

/// <summary>Owns the single STA thread and <see cref="Application"/> the view tests run on.</summary>
public sealed class WpfFixture : IDisposable
{
    private readonly Thread _thread;

    public WpfFixture()
    {
        var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        _thread = new Thread(() =>
        {
            try
            {
                // App is not instantiated: pumping the dispatcher would raise its Startup handler.
                _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, Resources = LoadAppResources() };
                ready.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception ex)
            {
                ready.SetException(ex);
                return;
            }

            Dispatcher.Run();
        })
        { IsBackground = true };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        Dispatcher = ready.Task.GetAwaiter().GetResult();
    }

    public Dispatcher Dispatcher { get; }

    public Task<T> RunAsync<T>(Func<T> action) => Dispatcher.InvokeAsync(() =>
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        return action();
    }).Task;

    // Application.Shutdown is deliberately not called: it would close any constructed MainWindow,
    // whose Closing handler writes the window position to the real user's registry.
    public void Dispose()
    {
        Dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(10));
    }

    private static ResourceDictionary LoadAppResources()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DeskSteward.slnx")))
            directory = directory.Parent;
        if (directory is null)
            throw new InvalidOperationException("DeskSteward.slnx was not found above the test output directory.");

        var root = XDocument.Load(Path.Combine(directory.FullName, "DeskSteward", "App.xaml")).Root!;
        var dictionary = new XElement(root.Descendants().First(e => e.Name.LocalName == "ResourceDictionary"));
        foreach (var declaration in root.Attributes().Where(a => a.IsNamespaceDeclaration))
        {
            if (dictionary.Attribute(declaration.Name) is null)
                dictionary.Add(new XAttribute(declaration));
        }

        return (ResourceDictionary)XamlReader.Parse(dictionary.ToString());
    }
}
