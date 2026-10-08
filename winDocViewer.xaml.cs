using System.ComponentModel;
using System.Windows;

namespace ChordSheetConverter;

public partial class DocViewerWindow : Window
{
    public bool ClosePermanently { get; set; }
    public DocViewerWindow() => InitializeComponent();
    private void DocViewerWindow_Closing(object sender,CancelEventArgs e)
    {
        if(ClosePermanently) return;
        e.Cancel=true;
        Hide();
    }
    public virtual void DisplayPdf(string path) => webBrowserPdf.Navigate(new Uri(path,UriKind.Absolute));
}
