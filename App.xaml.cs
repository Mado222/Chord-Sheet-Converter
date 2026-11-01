using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;

namespace ChordSheetConverter
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                base.OnExit(e);
            }
            finally
            {
                // OnExit runs after the windows close and before the dispatcher stops.
                // Disconnect clients that still hold providers for those windows.
                // https://learn.microsoft.com/windows/win32/api/uiautomationcoreapi/nf-uiautomationcoreapi-uiadisconnectallproviders
                int result = UiaDisconnectAllProviders();
                if (result < 0)
                    Trace.TraceWarning("UI Automation shutdown cleanup failed: 0x{0:X8}", result);
            }
        }

        [DllImport("UIAutomationCore.dll", ExactSpelling = true)]
        private static extern int UiaDisconnectAllProviders();
    }

}
