using System.IO;

namespace ChordSheetConverter;

public class MyPdfViewer : DocViewerWindow
{
    private readonly List<string> temporaryPdfs=[];
    private string? currentPdf;
    public MyPdfViewer() { webBrowserPdf.LoadCompleted += (_,_)=>Cleanup(currentPdf); }
    public override void DisplayPdf(string path)
    {
        currentPdf=Path.Combine(Path.GetTempPath(),"ChordSheetPreview-" + Guid.NewGuid().ToString("N") + ".pdf");
        File.Copy(path,currentPdf);
        temporaryPdfs.Add(currentPdf);
        base.DisplayPdf(currentPdf);
    }
    private void Cleanup(string? keep)
    {
        foreach(string path in temporaryPdfs.Where(p=>p!=keep).ToArray())
            if(TryDelete(path)) temporaryPdfs.Remove(path);
    }
    protected override void OnClosed(EventArgs e)
    {
        webBrowserPdf.Dispose();
        Cleanup(null);
        _=RetryCleanupAsync(temporaryPdfs.ToArray());
        base.OnClosed(e);
    }
    private static bool TryDelete(string path)
    {
        try { File.Delete(path); return true; }
        catch(IOException) { return false; }
        catch(UnauthorizedAccessException) { return false; }
    }
    private static async Task RetryCleanupAsync(string[] paths)
    {
        for(int attempt=0;attempt<5 && paths.Length>0;attempt++)
        {
            await Task.Delay(200);
            paths=paths.Where(p=>!TryDelete(p)).ToArray();
        }
    }
}
