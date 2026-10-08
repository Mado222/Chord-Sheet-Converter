using System.Windows;
using Microsoft.Win32;

namespace ChordSheetConverter;

public partial class SettingsWindow : Window
{
    public CustomSettings Settings { get; }
    private readonly CustomSettings originalSettings;
    public SettingsWindow(CustomSettings settings)
    {
        InitializeComponent();
        originalSettings=settings;
        Settings=settings.Copy();
        DataContext=Settings;
    }
    private void BrowseTemplateDirectory_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFolderDialog {InitialDirectory=Settings.DefaultTemplateDirectory};
        if(dialog.ShowDialog(this)==true) Settings.DefaultTemplateDirectory=dialog.FolderName;
    }
    private void BrowseOutputDirectory_Click(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFolderDialog {InitialDirectory=Settings.DefaultOutputDirectory};
        if(dialog.ShowDialog(this)==true) Settings.DefaultOutputDirectory=dialog.FolderName;
    }
    private void Save_Click(object sender,RoutedEventArgs e)
    {
        try { Settings.SaveSettings(); originalSettings.Apply(Settings); DialogResult=true; Close(); }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Settings",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    private void Cancel_Click(object sender,RoutedEventArgs e) { DialogResult=false; Close(); }
}
