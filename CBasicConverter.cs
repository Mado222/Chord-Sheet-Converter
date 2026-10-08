using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using ChordSheetConverter.Domain;
using static ChordSheetConverter.CScales;

namespace ChordSheetConverter;

// Facade retained for the WPF metadata dialog and existing callers.
public class CBasicConverter : IChordSheetAnalyzer
{
    protected virtual ISongReader? Reader => null;
    protected virtual ISongWriter? Writer => null;
    public SongMetadata Metadata { get; set; } = new();
    public IReadOnlyList<SongWarning> LastWarnings { get; protected set; } = [];
    public string Title { get=>Metadata.Title; set=>Metadata.Title=value; }
    public string SubTitle { get=>Metadata.SubTitle; set=>Metadata.SubTitle=value; }
    public string Composer { get=>Metadata.Composer; set=>Metadata.Composer=value; }
    public string Artist { get=>Metadata.Artist; set=>Metadata.Artist=value; }
    public string Lyricist { get=>Metadata.Lyricist; set=>Metadata.Lyricist=value; }
    public string Copyright { get=>Metadata.Copyright; set=>Metadata.Copyright=value; }
    public string Album { get=>Metadata.Album; set=>Metadata.Album=value; }
    public string Year { get=>Metadata.Year; set=>Metadata.Year=value; }
    public string Key { get=>Metadata.Key; set=>Metadata.Key=value; }
    public string Time { get=>Metadata.Time; set=>Metadata.Time=value; }
    public string Tempo { get=>Metadata.Tempo; set=>Metadata.Tempo=value; }
    public string Duration { get=>Metadata.Duration; set=>Metadata.Duration=value; }
    public string Capo { get=>Metadata.Capo; set=>Metadata.Capo=value; }
    public string Comment { get=>Metadata.Comment; set=>Metadata.Comment=value; }
    public virtual Dictionary<string,string> PropertyMapTags => new(SongMetadata.Tags);
    public Dictionary<string,string> PropertyMapDisplayNames { get; } = new()
    {
        ["Title"]="Song title",["SubTitle"]="Subtitle",["Composer"]="Composer",["Artist"]="Artist",["Lyricist"]="Lyricist",
        ["Copyright"]="Copyright",["Key"]="Key",["Time"]="Time signature",["Tempo"]="Tempo",["Capo"]="Capo"
    };
    public virtual SongDocument Read(string text)
    {
        var song=(Reader ?? throw new NotSupportedException("This format cannot read song text.")).Read(text);
        Metadata=song.Metadata with {};
        LastWarnings=song.Warnings.ToArray();
        return song;
    }
    public virtual string Write(SongDocument song)
    {
        Metadata=song.Metadata with {};
        LastWarnings=song.Warnings.ToArray();
        return (Writer ?? throw new NotSupportedException("This format requires document export.")).Write(song);
    }
    public virtual List<CChordSheetLine> Analyze(string text) => SongLineAdapter.ToLegacy(Read(text));
    public virtual List<CChordSheetLine> Analyze(string[] lines) => Analyze(LinesToString(lines));
    public virtual string Build(List<CChordSheetLine> lines) => Write(SongLineAdapter.FromLegacy(lines,Metadata));

    public void CopyPropertiesFrom<T>(T source)
    {
        Metadata=source switch { IChordSheetAnalyzer converter=>converter.Metadata with {},SongMetadata metadata=>metadata with {},_=>throw new ArgumentException("Expected song metadata.") };
    }
    public virtual string UpdateTags(string text)
    {
        var edited=Metadata with {};
        var song=Read(text);
        song.Metadata=edited;
        return Write(song);
    }
    public virtual string Transpose(string text,TranspositionParameters? parameters=null,int? steps=null)
    {
        if(steps==null && parameters==null) throw new ArgumentException("Select a transposition interval or target key.");
        if(steps!=null && parameters!=null) throw new ArgumentException("Choose either an interval or a target key.");
        if(parameters!=null && (parameters.SourceScaleType!=parameters.TargetScaleType || parameters.SourceMode!=parameters.TargetMode))
            throw new NotSupportedException("Transposition preserves chord quality. Changing scale type/mode is reharmonisation, not transposition.");
        int interval=steps ?? MusicTheory.Pitch(parameters!.TargetKey)-MusicTheory.Pitch(parameters.SourceKey);
        string? target=parameters?.TargetKey;
        if(parameters!=null && parameters.TargetScaleType!=ScaleType.Major) target+="m";
        var song=MusicTheory.Transpose(Read(text),interval,target);
        return Write(song);
    }
    public virtual string[] Transpose(string[] lines,TranspositionParameters? parameters=null,int? steps=null) => StringToLines(Transpose(LinesToString(lines),parameters,steps));
    public virtual string ConverToNashville(string text,string key,ScaleType scaleType=ScaleType.Major) => Write(MusicTheory.ToNashville(Read(text),key,scaleType));
    public virtual (CChordCollection chords,string lyrics) ExtractChords(string text)
    {
        var song=Read(text);
        var chords=new CChordCollection();
        foreach(var anchor in song.Chords) chords.AddChord(new(anchor.Symbol,anchor.Offset));
        return (chords,song.Nodes.OfType<LyricLine>().FirstOrDefault()?.Lyrics ?? "");
    }
    public static string[] StringToLines(string text) => SongText.Lines(text);
    public static string LinesToString(string[] lines) => string.Join(Environment.NewLine,lines);
    public static string GetLines(List<CChordSheetLine> lines) => string.Join(Environment.NewLine,lines.Select(l=>l.Line));
    public static string ConvertColorToHex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";
    public static bool IsFileInUse(string path)
    { try { using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None); return false; } catch(IOException) { return true; } }
    public static (List<string> chords,List<int> positions) ExtractChordsWithPositions(string text)
    {
        var chords=SongText.PositionedChords(text);
        return (chords.Select(c=>c.Symbol).ToList(),chords.Select(c=>c.Offset).ToList());
    }
    public static (List<string> chords,List<int> positions)? IsChordLine(string text)
    {
        var result=ExtractChordsWithPositions(text);
        return result.chords.Count>0 && result.chords.All(c=>ChordSymbol.TryParse(c,out _)) ? result : null;
    }
}
