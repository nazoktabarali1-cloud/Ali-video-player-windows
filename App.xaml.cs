using System.Windows;
using LibVLCSharp.Shared;

namespace AliPlayer;

public partial class App : Application
{
    public static string[] StartupArgs { get; private set; } = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        StartupArgs = e.Args;
        base.OnStartup(e);
        Core.Initialize();
    }
}
