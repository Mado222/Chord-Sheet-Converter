using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ChordSheetConverter;

public class DocxToPdfConverter
{
    private readonly string? libreOfficePath;
    public DocxToPdfConverter(string? libreOfficePath = null)
    {
        this.libreOfficePath = libreOfficePath ?? new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }
            .Select(p => Path.Combine(p, "LibreOffice", "program", "soffice.exe")).FirstOrDefault(File.Exists);
    }
    public bool IsWordInstalled() => Type.GetTypeFromProgID("Word.Application") != null;
    public bool IsLibreOfficeInstalled() => libreOfficePath != null && File.Exists(libreOfficePath);
    public bool IsAvailable => IsWordInstalled() || IsLibreOfficeInstalled();
    public Task ConvertDocxToPdfAsync(string source, string output)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { ConvertDocxToPdf(source, output); completion.SetResult(); }
            catch (Exception ex) { completion.SetException(ex); }
        }) { IsBackground = true, Name = "ChordSheet PDF export" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    public void ConvertDocxToPdf(string source, string output)
    {
        source = Path.GetFullPath(source);
        output = Path.GetFullPath(output);
        if (!File.Exists(source)) throw new FileNotFoundException("DOCX not found.", source);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        string directory = Path.Combine(Path.GetTempPath(), "ChordSheetPdf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string pdf = Path.Combine(directory, Path.GetFileNameWithoutExtension(source) + ".pdf");
            if (IsWordInstalled()) ConvertUsingWord(source, pdf);
            else if (IsLibreOfficeInstalled()) ConvertUsingLibreOffice(source, directory);
            else throw new InvalidOperationException("PDF export requires Microsoft Word or LibreOffice. The DOCX remains available.");
            if (!File.Exists(pdf) || new FileInfo(pdf).Length == 0) throw new IOException("PDF conversion did not produce a document.");
            File.Move(pdf, output, overwrite: true);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
    private static object? Invoke(object target, string member, BindingFlags flags, params object[] args) =>
        target.GetType().InvokeMember(member, flags, null, target, args);

    private static void ConvertUsingWord(string source, string output)
    {
        object? application = null, documents = null, document = null;
        try
        {
            var type = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException("Word is not installed.");
            application = Activator.CreateInstance(type) ?? throw new InvalidOperationException("Cannot start Word.");
            Invoke(application, "Visible", BindingFlags.SetProperty, false);
            Invoke(application, "DisplayAlerts", BindingFlags.SetProperty, 0);
            documents = Invoke(application, "Documents", BindingFlags.GetProperty) ?? throw new InvalidOperationException("Cannot access Word documents.");
            document = Invoke(documents, "Open", BindingFlags.InvokeMethod, source, false, true) ?? throw new InvalidOperationException("Cannot open DOCX.");
            Invoke(document, "ExportAsFixedFormat", BindingFlags.InvokeMethod, output, 17);
        }
        catch (Exception ex) { throw new IOException("Word PDF export failed: " + ex.Message, ex); }
        finally
        {
            // Close only the objects created by this operation, never other Word processes.
            try { if (document != null) Invoke(document, "Close", BindingFlags.InvokeMethod, false); }
            catch (Exception ex) { Trace.TraceWarning("Word Close: {0}", ex.Message); }
            finally
            {
                Release(document); Release(documents);
                try { if (application != null) Invoke(application, "Quit", BindingFlags.InvokeMethod, false); }
                catch (Exception ex) { Trace.TraceWarning("Word Quit: {0}", ex.Message); }
                finally { Release(application); }
            }
        }
    }
    private static void Release(object? value) { if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }

    private void ConvertUsingLibreOffice(string source, string directory)
    {
        var start = new ProcessStartInfo(libreOfficePath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { "-env:UserInstallation=" + new Uri(Path.Combine(directory, "profile")).AbsoluteUri,
            "--headless", "--convert-to", "pdf", "--outdir", directory, source }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Cannot start LibreOffice.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120_000)) { process.Kill(entireProcessTree: true); process.WaitForExit(); throw new TimeoutException("LibreOffice PDF export timed out."); }
        if (process.ExitCode != 0) throw new IOException($"LibreOffice PDF export failed ({process.ExitCode}): {stderr.GetAwaiter().GetResult()}");
        stdout.GetAwaiter().GetResult(); stderr.GetAwaiter().GetResult();
    }
}

