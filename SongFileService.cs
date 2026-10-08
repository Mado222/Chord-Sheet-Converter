using System.IO;
using ChordSheetConverter.Domain;
using static ChordSheetConverter.CAllConverters;

namespace ChordSheetConverter;

public sealed record SongFileOptions(FileFormatTypes Source,FileFormatTypes Target,string Template,
    int? TransposeSteps=null,TranspositionParameters? Transposition=null,string? NashvilleKey=null,
    CScales.ScaleType NashvilleScale=CScales.ScaleType.Major,bool ExportPdf=false);

public sealed record SongFileResult(string OutputPath,IReadOnlyList<SongWarning> Warnings);

// No UI or mutable converter state is shared between files.
public static class SongFileService
{
    public static void SaveText(string path,string text)
    {
        string temporary=Path.GetFullPath(path)+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { File.WriteAllText(temporary,text); File.Move(temporary,path,overwrite:true); }
        finally { if(File.Exists(temporary)) File.Delete(temporary); }
    }
    public static string SafeFileName(string title,string fallback="Untitled")
    {
        foreach(char c in Path.GetInvalidFileNameChars()) title=title.Replace(c,'_');
        title=title.Trim().TrimEnd('.');
        if(title.Length==0) title=fallback;
        string stem=title.Split('.')[0];
        if(new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(stem,StringComparer.OrdinalIgnoreCase)) title="_"+title;
        return title.Length>150 ? title[..150] : title;
    }
    public static async Task<SongFileResult> ConvertAsync(string input,string directory,SongFileOptions options,CancellationToken cancellationToken=default)
    {
        string text=await File.ReadAllTextAsync(input,cancellationToken);
        var converters=new CAllConverters();
        var song=converters.Read(options.Source,text);
        if(options.Transposition!=null)
        {
            var p=options.Transposition;
            if(p.SourceScaleType!=p.TargetScaleType || p.SourceMode!=p.TargetMode) throw new NotSupportedException("Batch transposition preserves scale type and chord quality.");
            song=MusicTheory.Transpose(song,MusicTheory.Pitch(p.TargetKey)-MusicTheory.Pitch(p.SourceKey),p.TargetKey+(p.TargetScaleType==CScales.ScaleType.Major ? "" : "m"));
        }
        else if(options.TransposeSteps!=null) song=MusicTheory.Transpose(song,options.TransposeSteps.Value);
        else if(options.NashvilleKey!=null) song=MusicTheory.ToNashville(song,options.NashvilleKey,options.NashvilleScale);
        string extension=FileExtensions[options.Target][0];
        string name=SafeFileName(song.Metadata.Title,SafeFileName(Path.GetFileNameWithoutExtension(input)));
        Directory.CreateDirectory(directory);
        string output=Path.Combine(directory,name+extension);
        // Batch never silently overwrites an existing document or its input.
        for(int suffix=2;File.Exists(output);suffix++) output=Path.Combine(directory,$"{name} ({suffix}){extension}");
        cancellationToken.ThrowIfCancellationRequested();
        if(options.Target==FileFormatTypes.DOCX)
        {
            converters.Write(options.Target,song); // Collect warnings for non-transferable directives.
            CDocxFormatter.Export(options.Template,output,song);
            if(options.ExportPdf)
            {
                try { await new DocxToPdfConverter().ConvertDocxToPdfAsync(output,Path.ChangeExtension(output,"pdf")); }
                catch(Exception ex) { song.Warnings.Add(new(0,"DOCX saved; PDF export failed: "+ex.Message)); }
            }
        }
        else
        {
            string temporary=output+"."+Guid.NewGuid().ToString("N")+".tmp";
            try { await File.WriteAllTextAsync(temporary,converters.Write(options.Target,song),cancellationToken); File.Move(temporary,output); }
            finally { if(File.Exists(temporary)) File.Delete(temporary); }
        }
        return new(output,song.Warnings.ToArray());
    }
}
