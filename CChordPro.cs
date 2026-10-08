using ChordSheetConverter.Domain;
using static ChordSheetConverter.CScales;

namespace ChordSheetConverter;

public class CChordPro : CBasicConverter
{
    private static readonly ChordProCodec Codec=new();
    protected override ISongReader Reader => Codec;
    protected override ISongWriter Writer => Codec;
    public override (CChordCollection chords,string lyrics) ExtractChords(string text)
    {
        var line=SongText.ParseInline(text);
        var chords=new CChordCollection();
        foreach(var anchor in line.Chords) chords.AddChord(new(anchor.Symbol,anchor.Offset));
        return (chords,line.Lyrics);
    }
    public static string ConvertChordProToNashville(string text,string key,ScaleType type=ScaleType.Major) => new CChordPro().ConverToNashville(text,key,type);
    public static string[] ConvertChordProToNashville(string[] lines,string key,ScaleType type=ScaleType.Major) => StringToLines(ConvertChordProToNashville(LinesToString(lines),key,type));
}
