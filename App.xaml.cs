using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;

namespace FPS160Tuner;

/// <summary>
/// Interaction logic for App.xaml.
/// Runtime self-elevation: the exe manifest is asInvoker, and the app relaunches
/// itself with a standard UAC prompt when not already elevated. This works from
/// every launch path (post-install launch, Start Menu, desktop shortcut, portable
/// double-click), where a requireAdministrator manifest through Inno's [Run]
/// postinstall launch can fail silently.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        bool alreadyRetried = e.Args.Any(a => a == "--elevated");
        if (!IsAdministrator() && !alreadyRetried)
        {
            try
            {
                var psi = new ProcessStartInfo(Environment.ProcessPath!)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    Arguments = "--elevated",
                    WorkingDirectory = Environment.CurrentDirectory
                };
                Process.Start(psi);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                MessageBox.Show("Administrator rights are required to run STS Tuner (the tweaks change registry/services/power settings).\n\nThe app closed — please accept the prompt to continue.",
                    "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not request administrator rights ({ex.Message}).\n\nThe app closed.",
                    "STS Tuner", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }
}
