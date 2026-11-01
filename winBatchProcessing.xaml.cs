using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using static ChordSheetConverter.CAllConverters;

namespace ChordSheetConverter;

public partial class winBatchProcessing : Window, INotifyPropertyChanged
{
    public ObservableCollection<CFileItem> FileItems { get; } = [];
    public SongFileOptions Options { get; set; } = new(FileFormatTypes.ChordPro,FileFormatTypes.DOCX,"");
    private string savingPath="";
    private CancellationTokenSource? cancellation;
    private bool closeAfterCancellation;
    public string SavingPath { get=>savingPath; set { savingPath=value; PropertyChanged?.Invoke(this,new(nameof(SavingPath))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    public winBatchProcessing() { InitializeComponent(); DataContext=this; }
    private void Window_Loaded(object sender,RoutedEventArgs e) { Title=$"Batch: {Options.Source} → {Options.Target}"; }
    private void pbSaveTo_MouseUp(object sender,MouseButtonEventArgs e)
    {
        var dialog=new Microsoft.Win32.OpenFolderDialog { InitialDirectory=Directory.Exists(SavingPath) ? SavingPath : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if(dialog.ShowDialog(this)==true) SavingPath=dialog.FolderName;
    }
    private async void btBatchConvert_Click(object sender,RoutedEventArgs e)
    {
        if(cancellation!=null) { cancellation.Cancel(); return; }
        if(FileItems.Count==0) return;
        cancellation=new CancellationTokenSource();
        closeAfterCancellation=false;
        dgvFiles.IsEnabled=gbSaveTo.IsEnabled=btClear.IsEnabled=false;
        btBatchConvert.Content="Cancel";
        pbBatchConvert.Maximum=FileItems.Count; pbBatchConvert.Value=0; pbBatchConvert.Visibility=Visibility.Visible;
        var snapshot=FileItems.ToArray();
        foreach(var item in snapshot) item.processStatus="Not processed";
        string? selected=rbSelected.IsChecked==true ? SavingPath : null;
        var options=Options with { Transposition=Options.Transposition?.Copy() };
        try
        {
            foreach(var item in snapshot)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                item.processStatus="Processing";
                try
                {
                    string target=selected ?? Path.GetDirectoryName(Path.GetFullPath(item.fileNamePath))!;
                    var result=await Task.Run(()=>SongFileService.ConvertAsync(item.fileNamePath,target,options,cancellation.Token));
                    item.processStatus=result.Warnings.Count==0 ? "Saved: "+result.OutputPath : "Saved with warnings: "+string.Join("; ",result.Warnings.Select(w=>w.Message));
                }
                catch(OperationCanceledException) { item.processStatus="Cancelled"; throw; }
                catch(Exception ex) { item.processStatus="Failed: "+ex.Message; }
                pbBatchConvert.Value++;
            }
        }
        catch(OperationCanceledException) { foreach(var item in snapshot.Where(f=>f.processStatus=="Not processed")) item.processStatus="Cancelled"; }
        finally
        {
            cancellation.Dispose(); cancellation=null;
            dgvFiles.IsEnabled=gbSaveTo.IsEnabled=btClear.IsEnabled=true;
            btBatchConvert.Content="Batch Convert";
            pbBatchConvert.Visibility=Visibility.Collapsed;
            if(closeAfterCancellation) Close();
        }
    }
    protected override void OnClosing(CancelEventArgs e)
    {
        if(cancellation!=null) { closeAfterCancellation=true; cancellation.Cancel(); e.Cancel=true; }
        base.OnClosing(e);
    }
    private void btClear_Click(object sender,RoutedEventArgs e) => FileItems.Clear();
    private string[] GetSupportedDroppedFiles(DragEventArgs e)
    {
        if(cancellation!=null || (e.AllowedEffects & DragDropEffects.Copy)==0 ||
            !e.Data.GetDataPresent(DataFormats.FileDrop) ||
            e.Data.GetData(DataFormats.FileDrop) is not string[] files) return [];

        return files.Where(file=>File.Exists(file) &&
            FileExtensions[Options.Source].Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase)).ToArray();
    }
    private void dgvFiles_PreviewDragOver(object sender,DragEventArgs e)
    {
        e.Effects=GetSupportedDroppedFiles(e).Length>0 ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled=true;
    }
    private void dgvFiles_Drop(object sender,DragEventArgs e)
    {
        var files=GetSupportedDroppedFiles(e);
        e.Effects=files.Length>0 ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled=true;
        foreach(string file in files)
        {
            if(!FileItems.Any(f=>f.fileNamePath.Equals(file,StringComparison.OrdinalIgnoreCase)))
                FileItems.Add(new(file,"Not processed"));
        }
    }
    private void rbOriginal_Checked(object sender,RoutedEventArgs e) { if(spSavePath!=null) spSavePath.Visibility=Visibility.Collapsed; }
    private void rbSelected_Checked(object sender,RoutedEventArgs e) { if(spSavePath!=null) spSavePath.Visibility=Visibility.Visible; }
}
