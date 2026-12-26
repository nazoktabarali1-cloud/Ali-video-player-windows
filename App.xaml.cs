using System.Windows;
using LibVLCSharp.Shared;

namespace AliPlayer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Core.Initialize();
    }
}
