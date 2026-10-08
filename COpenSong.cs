using ChordSheetConverter.Domain;

namespace ChordSheetConverter;

public class COpenSong : CBasicConverter
{
    private static readonly OpenSongCodec Codec=new();
    protected override ISongReader Reader => Codec;
    protected override ISongWriter Writer => Codec;
    public override Dictionary<string,string> PropertyMapTags => new(SongMetadata.Tags) { ["Composer"]="author",["Time"]="time_sig" };
    public override (CChordCollection chords,string lyrics) ExtractChords(string text)
    {
        var chords=new CChordCollection();
        if(text.StartsWith('.')) text=text[1..];
        foreach(var anchor in SongText.PositionedChords(text)) chords.AddChord(new(anchor.Symbol,anchor.Offset));
        return (chords,"");
    }
}
