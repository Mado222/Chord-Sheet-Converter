using ChordSheetConverter.Domain;

namespace ChordSheetConverter;

public class CUltimateGuitar : CBasicConverter
{
    private static readonly PlainTextCodec Codec=new();
    protected override ISongReader Reader => Codec;
    protected override ISongWriter Writer => Codec;
    public override (CChordCollection chords,string lyrics) ExtractChords(string text)
    {
        var chords=new CChordCollection();
        if(IsChordLine(text)!=null) foreach(var anchor in SongText.PositionedChords(text)) chords.AddChord(new(anchor.Symbol,anchor.Offset));
        return (chords,text);
    }
}
