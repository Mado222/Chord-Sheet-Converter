using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChordSheetConverter;

public class CustomSettings : INotifyPropertyChanged
{
    private string templateDirectory="", outputDirectory="";
    private readonly string settingsFile;
    public event PropertyChangedEventHandler? PropertyChanged;
    public string DefaultTemplateDirectory { get=>templateDirectory; set { templateDirectory=value; PropertyChanged?.Invoke(this,new(nameof(DefaultTemplateDirectory))); } }
    public string DefaultOutputDirectory { get=>outputDirectory; set { outputDirectory=value; PropertyChanged?.Invoke(this,new(nameof(DefaultOutputDirectory))); } }
    [JsonIgnore] public string? LoadWarning { get; private set; }
    public CustomSettings() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ChordSheetConverter","settings.json")) { }
    public CustomSettings(string path) { settingsFile=path; }
    public string GetFullPathFromTemplateFileName(string name) => Path.Combine(DefaultTemplateDirectory,name);
    public void LoadSettings()
    {
        ApplyDefaults();
        LoadWarning=null;
        if(File.Exists(settingsFile))
        {
            try
            {
                var loaded=JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(settingsFile), new JsonSerializerOptions { PropertyNameCaseInsensitive=true });
                if(loaded!=null)
                {
                    if(IsValidDirectory(loaded.DefaultTemplateDirectory)) DefaultTemplateDirectory=loaded.DefaultTemplateDirectory!;
                    if(IsValidDirectory(loaded.DefaultOutputDirectory)) DefaultOutputDirectory=loaded.DefaultOutputDirectory!;
                }
            }
            catch(Exception ex) when(ex is JsonException or IOException or UnauthorizedAccessException)
            { LoadWarning="Settings could not be read; defaults are in use. " + ex.Message; }
        }
        Directory.CreateDirectory(DefaultTemplateDirectory);
        Directory.CreateDirectory(DefaultOutputDirectory);
        if(!File.Exists(settingsFile)) SaveSettings();
    }
    private static bool IsValidDirectory(string? path)
    {
        try { return !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) && Path.GetFullPath(path).IndexOfAny(Path.GetInvalidPathChars())<0; }
        catch(ArgumentException) { return false; }
    }
    private void ApplyDefaults()
    {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"ChordSheetConverter");
        DefaultTemplateDirectory=Path.Combine(root,"Templates"); DefaultOutputDirectory=root;
    }
    public void SetDefaults() { ApplyDefaults(); Directory.CreateDirectory(DefaultTemplateDirectory); Directory.CreateDirectory(DefaultOutputDirectory); SaveSettings(); }
    public void SaveSettings()
    {
        if(!IsValidDirectory(DefaultTemplateDirectory) || !IsValidDirectory(DefaultOutputDirectory)) throw new ArgumentException("Select valid absolute template and output directories.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settingsFile))!);
        string temporary=settingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(new SettingsData(DefaultTemplateDirectory,DefaultOutputDirectory), new JsonSerializerOptions { WriteIndented=true }));
            File.Move(temporary,settingsFile,overwrite:true);
        }
        finally { if(File.Exists(temporary)) File.Delete(temporary); }
    }
    public CustomSettings Copy() => new(settingsFile) {DefaultTemplateDirectory=DefaultTemplateDirectory,DefaultOutputDirectory=DefaultOutputDirectory};
    public void Apply(CustomSettings settings) { DefaultTemplateDirectory=settings.DefaultTemplateDirectory; DefaultOutputDirectory=settings.DefaultOutputDirectory; }
    public void GetSettings() { if(new SettingsWindow(this).ShowDialog()==true) SaveSettings(); }
    private sealed record SettingsData(string? DefaultTemplateDirectory,string? DefaultOutputDirectory);
}
