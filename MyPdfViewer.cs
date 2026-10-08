using System.IO;

namespace ChordSheetConverter;

public class MyPdfViewer : DocViewerWindow
{
    private string? temporaryPdf;
    public override void DisplayPdf(string path)
    {
        if(temporaryPdf!=null) TryDelete(temporaryPdf);
        temporaryPdf=Path.Combine(Path.GetTempPath(),"ChordSheetPreview-" + Guid.NewGuid().ToString("N") + ".pdf");
        File.Copy(path,temporaryPdf);
        base.DisplayPdf(temporaryPdf);
    }
    protected override void OnClosed(EventArgs e)
    {
        webBrowserPdf.Dispose();
        if(temporaryPdf!=null) TryDelete(temporaryPdf);
        base.OnClosed(e);
    }
    private static void TryDelete(string path) { try { File.Delete(path); } catch(IOException) { } catch(UnauthorizedAccessException) { } }
}
