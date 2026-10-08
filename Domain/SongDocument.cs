namespace ChordSheetConverter.Domain;

public enum SectionKind { Verse, Chorus, Bridge, Other }
public enum SongFormat { ChordPro, OpenSong, PlainText }

public sealed record SongMetadata
{
    public string Title { get; set; } = "";
    public string SubTitle { get; set; } = "";
    public string Composer { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Lyricist { get; set; } = "";
    public string Copyright { get; set; } = "";
    public string Album { get; set; } = "";
    public string Year { get; set; } = "";
    public string Key { get; set; } = "";
    public string Time { get; set; } = "";
    public string Tempo { get; set; } = "";
    public string Duration { get; set; } = "";
    public string Capo { get; set; } = "";
    public string Comment { get; set; } = "";
    public static readonly IReadOnlyDictionary<string, string> Tags = new Dictionary<string, string>
    {
        ["Title"]="title", ["SubTitle"]="subtitle", ["Composer"]="composer", ["Artist"]="artist",
        ["Lyricist"]="lyricist", ["Copyright"]="copyright", ["Album"]="album", ["Year"]="year",
        ["Key"]="key", ["Time"]="time", ["Tempo"]="tempo", ["Duration"]="duration", ["Capo"]="capo", ["Comment"]="comment"
    };
    public string Get(string property) => property switch
    {
        "Title"=>Title, "SubTitle"=>SubTitle, "Composer"=>Composer, "Artist"=>Artist, "Lyricist"=>Lyricist,
        "Copyright"=>Copyright, "Album"=>Album, "Year"=>Year, "Key"=>Key, "Time"=>Time, "Tempo"=>Tempo,
        "Duration"=>Duration, "Capo"=>Capo, "Comment"=>Comment, _=>throw new ArgumentException("Unknown metadata: " + property)
    };
    public void Set(string property, string value)
    {
        switch (property)
        {
            case "Title": Title=value; break; case "SubTitle": SubTitle=value; break; case "Composer": Composer=value; break;
            case "Artist": Artist=value; break; case "Lyricist": Lyricist=value; break; case "Copyright": Copyright=value; break;
            case "Album": Album=value; break; case "Year": Year=value; break; case "Key": Key=value; break;
            case "Time": Time=value; break; case "Tempo": Tempo=value; break; case "Duration": Duration=value; break;
            case "Capo": Capo=value; break; case "Comment": Comment=value; break;
            default: throw new ArgumentException("Unknown metadata: " + property);
        }
    }
}

public abstract record SongNode { public int SourceLine { get; init; } }
public sealed record ChordAnchor(string Symbol, int Offset);
public sealed record LyricLine(string Lyrics, IReadOnlyList<ChordAnchor> Chords, SectionKind Section = SectionKind.Verse) : SongNode;
public sealed record SectionStart(SectionKind Kind, string Label, string Identifier = "") : SongNode;
public sealed record SectionEnd(SectionKind Kind, string Label) : SongNode;
public sealed record CommentLine(string Text) : SongNode;
public sealed record BlankLine : SongNode;
public sealed record PageBreak : SongNode;
public sealed record ColumnBreak : SongNode;
public sealed record RawDirective(string Text, SongFormat Format) : SongNode;
public sealed record SongWarning(int Line, string Message);

public sealed class SongDocument
{
    public SongMetadata Metadata { get; set; } = new();
    public List<SongNode> Nodes { get; } = [];
    public List<SongWarning> Warnings { get; } = [];
    // Preserve native OpenSong fields such as presentation order and application-specific settings.
    public List<string> OpenSongExtensions { get; } = [];
    public SongDocument Clone()
    {
        var copy = new SongDocument { Metadata = Metadata with { } };
        copy.Nodes.AddRange(Nodes.Select(n => n is LyricLine l ? l with { Chords = l.Chords.ToArray() } : n));
        copy.Warnings.AddRange(Warnings);
        copy.OpenSongExtensions.AddRange(OpenSongExtensions);
        return copy;
    }
    public IEnumerable<ChordAnchor> Chords => Nodes.OfType<LyricLine>().SelectMany(l => l.Chords);
}

// Format readers and writers are separate capabilities; DOCX is never a text reader.
public interface ISongReader { SongDocument Read(string text); }
public interface ISongWriter { string Write(SongDocument song); }

public static class SongText
{
    public static string[] Lines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
    public static LyricLine ParseInline(string text, SectionKind section = SectionKind.Verse)
    {
        var lyrics = new System.Text.StringBuilder();
        var chords = new List<ChordAnchor>();
        for (int i=0; i<text.Length; i++)
        {
            int end = text[i] == '[' ? text.IndexOf(']', i+1) : -1;
            if (end > i+1 && !text[(i+1)..end].Contains('['))
            { chords.Add(new(text[(i+1)..end], lyrics.Length)); i=end; }
            else lyrics.Append(text[i]);
        }
        return new(lyrics.ToString(), chords, section);
    }
    public static string Inline(LyricLine line)
    {
        var output = new System.Text.StringBuilder();
        int offset = 0;
        foreach (var anchor in line.Chords.OrderBy(c=>c.Offset))
        {
            if (anchor.Offset < 0) throw new ArgumentException("Chord offset cannot be negative.");
            int until = Math.Min(anchor.Offset, line.Lyrics.Length);
            if (until > offset) { output.Append(line.Lyrics[offset..until]); offset=until; }
            if (anchor.Offset > line.Lyrics.Length) output.Append(' ', anchor.Offset - Math.Max(offset, line.Lyrics.Length));
            output.Append('[').Append(anchor.Symbol).Append(']');
            offset=Math.Max(offset, anchor.Offset);
        }
        if (offset < line.Lyrics.Length) output.Append(line.Lyrics[offset..]);
        return output.ToString();
    }
    public static IReadOnlyList<ChordAnchor> PositionedChords(string text) =>
        System.Text.RegularExpressions.Regex.Matches(text, @"\S+").Cast<System.Text.RegularExpressions.Match>()
            .Select(m=>new ChordAnchor(m.Value, m.Index)).ToArray();

    // Two-line formats have no way to represent overlapping labels: shift both rows together.
    public static (string chords, string lyrics) Layout(LyricLine line)
    {
        string lyrics = line.Lyrics;
        var output = new System.Text.StringBuilder();
        int shift=0;
        foreach (var chord in line.Chords.OrderBy(c=>c.Offset))
        {
            int position = chord.Offset + shift;
            if (position < 0) throw new ArgumentException("Chord offset cannot be negative.");
            int required = output.Length == 0 ? 0 : output.Length+1;
            if (position < required)
            {
                lyrics=lyrics.PadRight(position).Insert(position, new string(' ', required-position));
                shift+=required-position; position=required;
            }
            output.Append(' ', position-output.Length).Append(chord.Symbol);
        }
        return (output.ToString(), lyrics);
    }
}
