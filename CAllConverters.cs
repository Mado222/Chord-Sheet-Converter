using ChordSheetConverter.Domain;
using System.Xml.Linq;

namespace ChordSheetConverter;

public class CAllConverters
{
    public enum FileFormatTypes { ChordPro,UltimateGuitar,OpenSong,DOCX }
    public static Dictionary<FileFormatTypes,string[]> FileExtensions { get; } = new()
    {
        [FileFormatTypes.ChordPro]=[".cho",".chopro",".crd",".xml",""],[FileFormatTypes.UltimateGuitar]=[".txt"],
        [FileFormatTypes.OpenSong]=[".xml",""],[FileFormatTypes.DOCX]=[".docx"]
    };
    private readonly Dictionary<FileFormatTypes,IChordSheetAnalyzer> converters=new()
    {
        [FileFormatTypes.ChordPro]=new CChordPro(),[FileFormatTypes.UltimateGuitar]=new CUltimateGuitar(),
        [FileFormatTypes.OpenSong]=new COpenSong(),[FileFormatTypes.DOCX]=new CDocxFormatter()
    };
    public SongDocument? LastSong { get; private set; }
    public IReadOnlyList<SongWarning> Warnings => LastSong?.Warnings ?? (IReadOnlyList<SongWarning>)Array.Empty<SongWarning>();
    public IChordSheetAnalyzer GetConverter(FileFormatTypes format) => converters[format];
    public void ReplaceConverterWithNewObject(FileFormatTypes format) => converters[format]=format switch
    {
        FileFormatTypes.ChordPro=>new CChordPro(),FileFormatTypes.OpenSong=>new COpenSong(),
        FileFormatTypes.UltimateGuitar=>new CUltimateGuitar(),FileFormatTypes.DOCX=>new CDocxFormatter(),
        _=>throw new ArgumentOutOfRangeException(nameof(format))
    };
    public SongDocument Read(FileFormatTypes format,string text) => LastSong=GetConverter(format).Read(text);
    public string Write(FileFormatTypes format,SongDocument song)
    {
        LastSong=song;
        foreach(var line in song.Nodes.OfType<LyricLine>().Where(l=>SongText.Layout(l).lyrics!=l.Lyrics))
        {
            var warning=new SongWarning(line.SourceLine,"Overlapping chord labels require additional spacing in two-line output.");
            if(format!=FileFormatTypes.ChordPro && !song.Warnings.Contains(warning)) song.Warnings.Add(warning);
        }
        SongFormat? target=format switch { FileFormatTypes.ChordPro=>SongFormat.ChordPro,FileFormatTypes.OpenSong=>SongFormat.OpenSong,FileFormatTypes.UltimateGuitar=>SongFormat.PlainText,_=>null };
        foreach(var raw in song.Nodes.OfType<RawDirective>().Where(r=>r.Format!=target))
        {
            var warning=new SongWarning(raw.SourceLine,"Unsupported directive is retained as text/comment in the output: " + raw.Text);
            if(!song.Warnings.Contains(warning)) song.Warnings.Add(warning);
        }
        if(target!=SongFormat.OpenSong && song.OpenSongExtensions.Count>0)
        {
            var fields=song.OpenSongExtensions.Select(xml=>XElement.Parse(xml))
                .Where(e=>e.HasAttributes || e.HasElements || !string.IsNullOrWhiteSpace(e.Value))
                .Select(e=>e.Name.LocalName).Distinct().ToArray();
            if(fields.Length>0)
            {
                string targetName=format==FileFormatTypes.UltimateGuitar ? "Text" : format.ToString();
                var warning=new SongWarning(0,$"OpenSong-Zusatzfelder werden nicht nach {targetName} übernommen: {string.Join(", ",fields)}. Die Konvertierung wird fortgesetzt.");
                if(!song.Warnings.Contains(warning)) song.Warnings.Add(warning);
            }
        }
        return GetConverter(format).Write(song);
    }
    public List<CChordSheetLine> Analyze(FileFormatTypes format,string text) => SongLineAdapter.ToLegacy(Read(format,text));
    public List<CChordSheetLine> Analyze(FileFormatTypes format,string[] lines) => Analyze(format,CBasicConverter.LinesToString(lines));
    public string Build(FileFormatTypes format,List<CChordSheetLine> lines) => Write(format,SongLineAdapter.FromLegacy(lines,GetConverter(format).Metadata));
    public (string newSong,List<CChordSheetLine> chordSheetLines) Convert(FileFormatTypes source,FileFormatTypes target,string text)
    {
        var song=Read(source,text);
        string output=Write(target,song);
        return (output,SongLineAdapter.ToLegacy(song));
    }
    public void CopyPropertiesFrom<T>(FileFormatTypes target,T source) => GetConverter(target).CopyPropertiesFrom(source);
    public string UpdateTags(FileFormatTypes format,string text,bool showInputWindow=true)
    {
        var converter=GetConverter(format);
        if(showInputWindow)
        {
            converter.Read(text);
            var original=converter.Metadata with {};
            if(new InputWindow(converter).ShowDialog()!=true) { converter.Metadata=original; return text; }
        }
        string result=converter.UpdateTags(text);
        LastSong=converter.Read(result);
        return result;
    }
    public (CChordCollection chords,string lyrics) ExtractChords(FileFormatTypes format,string line) => GetConverter(format).ExtractChords(line);
    public string[] ExtractAllChords(FileFormatTypes format,string[] text) => Read(format,CBasicConverter.LinesToString(text)).Chords.Select(c=>c.Symbol).ToArray();
}
