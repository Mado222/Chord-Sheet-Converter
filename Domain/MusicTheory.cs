using System.Text.RegularExpressions;
using static ChordSheetConverter.CScales;

namespace ChordSheetConverter.Domain;

public sealed record ChordSymbol(string Root, string Suffix, string? Bass, bool Nashville)
{
    public static bool TryParse(string text, out ChordSymbol chord)
    {
        chord = null!;
        var match = Regex.Match(text, @"^(?<root>[A-GH][#b♯♭]?|[#b♯♭]?[1-7])(?<tail>.*)$");
        if (!match.Success) return false;
        string root=match.Groups["root"].Value, tail=match.Groups["tail"].Value;
        bool nashville=char.IsDigit(root[^1]);
        string? bass=null;
        int slash=tail.LastIndexOf('/');
        if (slash>=0 && Regex.IsMatch(tail[(slash+1)..], @"^(?:[A-GH][#b♯♭]?|[#b♯♭]?[1-7])$"))
        { bass=tail[(slash+1)..]; tail=tail[..slash]; }
        // Deliberately reject prose tokens while supporting compound chord extensions.
        if (!Regex.IsMatch(tail, @"^(?:maj|min|dim|aug|sus|add|omit|alt|no|m|M|ø|°|\+|-|\^|[0-9#b♯♭()/])*$")) return false;
        chord=new(root, tail, bass, nashville);
        return true;
    }
    public override string ToString() => Root + Suffix + (Bass == null ? "" : "/" + Bass);
}

public static class MusicTheory
{
    private static readonly string[] Sharps = ["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];
    private static readonly string[] Flats = ["C","Db","D","Eb","E","F","Gb","G","Ab","A","Bb","B"];
    public static int Mod(int value, int size=12) => ((value%size)+size)%size;
    public static int Pitch(string note)
    {
        var match=Regex.Match(note.Trim(), @"^(?<name>[A-GH])(?<acc>[#b♯♭]?)(?:m|min|minor|maj|major)?$", RegexOptions.IgnoreCase);
        if (!match.Success) throw new ArgumentException("Invalid note/key: " + note);
        int pitch=match.Groups["name"].Value.ToUpperInvariant() switch { "C"=>0,"D"=>2,"E"=>4,"F"=>5,"G"=>7,"A"=>9,"B" or "H"=>11,_=>0 };
        return Mod(pitch + (match.Groups["acc"].Value switch { "#" or "♯"=>1, "b" or "♭"=>-1, _=>0 }));
    }
    public static bool PreferFlats(string key)
    {
        if (key.Contains('b') || key.Contains('♭')) return true;
        return key is "F" or "Dm" or "Gm" or "Cm" or "Fm";
    }
    public static string Note(int pitch, bool flats=false) => (flats ? Flats : Sharps)[Mod(pitch)];
    public static int[] Intervals(ScaleType type) => type switch
    {
        ScaleType.Major=>[0,2,4,5,7,9,11], ScaleType.NaturalMinor=>[0,2,3,5,7,8,10],
        ScaleType.HarmonicMinor=>[0,2,3,5,7,8,11], ScaleType.MelodicMinor=>[0,2,3,5,7,9,11],
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    public static string Transpose(string symbol, int steps, bool flats=false)
    {
        if (!ChordSymbol.TryParse(symbol, out var chord)) throw new ArgumentException("Unsupported chord: " + symbol);
        // Relative Nashville numbers remain invariant under a change of song key.
        if (chord.Nashville) return symbol;
        string? bass=chord.Bass == null ? null : char.IsDigit(chord.Bass[^1]) ? chord.Bass : Note(Pitch(chord.Bass)+steps, flats);
        return new ChordSymbol(Note(Pitch(chord.Root)+steps, flats), chord.Suffix, bass, false).ToString();
    }
    public static string Nashville(string symbol, string key, ScaleType type)
    {
        if (!ChordSymbol.TryParse(symbol, out var chord)) throw new ArgumentException("Unsupported chord: " + symbol);
        if (chord.Nashville) return symbol;
        int root=Pitch(key);
        string Degree(string note)
        {
            if (char.IsDigit(note[^1])) return note;
            int relative=Mod(Pitch(note)-root);
            var candidate=Intervals(type).Select((p,i)=>new { Degree=i+1, Difference=Mod(relative-p+6)-6 })
                .OrderBy(v=>Math.Abs(v.Difference)).ThenBy(v=>v.Difference>0).First();
            return (candidate.Difference<0 ? new string('b', -candidate.Difference) : new string('#', candidate.Difference)) + candidate.Degree;
        }
        return new ChordSymbol(Degree(chord.Root), chord.Suffix, chord.Bass == null ? null : Degree(chord.Bass), true).ToString();
    }
    public static SongDocument Transpose(SongDocument source, int steps, string? targetKey=null)
    {
        var song=Transform(source, c=>Transpose(c, steps, PreferFlats(targetKey ?? source.Metadata.Key)));
        if (targetKey != null) song.Metadata.Key=targetKey;
        else if (song.Metadata.Key.Length>0)
        {
            try { song.Metadata.Key=Note(Pitch(song.Metadata.Key)+steps, PreferFlats(song.Metadata.Key)) + (song.Metadata.Key.EndsWith('m') ? "m" : ""); }
            catch (ArgumentException) { song.Warnings.Add(new(0, "The existing key could not be updated.")); }
        }
        return song;
    }
    public static SongDocument ToNashville(SongDocument source, string key, ScaleType type)
    {
        Pitch(key); // Validate before returning any transformed content.
        var song=Transform(source, c=>Nashville(c, key, type));
        string tonic=key.EndsWith('m') ? key[..^1] : key;
        song.Metadata.Key=tonic+(type==ScaleType.Major ? "" : "m");
        return song;
    }
    private static SongDocument Transform(SongDocument source, Func<string,string> transform)
    {
        var song=source.Clone();
        for (int i=0; i<song.Nodes.Count; i++)
            if (song.Nodes[i] is LyricLine line)
            {
                var chords = line.Chords.Select(anchor =>
                {
                    try { return anchor with { Symbol=transform(anchor.Symbol) }; }
                    catch (ArgumentException) { song.Warnings.Add(new(line.SourceLine, $"Preserved unsupported chord/annotation: {anchor.Symbol}")); return anchor; }
                }).ToArray();
                song.Nodes[i]=line with { Chords=chords };
            }
        return song;
    }
    public static string GuessKey(IEnumerable<string> symbols)
    {
        var chords=symbols.Select(s=>ChordSymbol.TryParse(s,out var c) ? c : null).Where(c=>c != null && !c.Nashville).ToArray();
        if (chords.Length==0) return "";
        var candidates=new List<(string key,int score)>();
        for(int root=0;root<12;root++)
        foreach(bool minor in new[]{false,true})
        {
            var notes=Intervals(minor ? ScaleType.NaturalMinor : ScaleType.Major);
            string[] qualities=minor ? ["m","dim","","m","m","",""] : ["","m","m","","","m","dim"];
            int score=0;
            foreach(var chord in chords)
            {
                int degree=Array.IndexOf(notes, Mod(Pitch(chord!.Root)-root));
                if(degree<0) { score-=2; continue; }
                bool isMinor=chord.Suffix.StartsWith('m') && !chord.Suffix.StartsWith("maj");
                string quality=chord.Suffix.StartsWith("dim") ? "dim" : isMinor ? "m" : "";
                score+=quality==qualities[degree] ? 3 : 1;
            }
            if(Pitch(chords[^1]!.Root)==root) score+=2;
            candidates.Add((Note(root, chords.Any(c=>c!.Root.Contains('b'))) + (minor ? "m" : ""),score));
        }
        return candidates.OrderByDescending(c=>c.score).First().key;
    }
}
