using ChordSheetConverter.Domain;

namespace ChordSheetConverter;

public static class CScales
{
    public static readonly List<string> chromaticScale=["C","C#","Db","D","D#","Eb","E","F","F#","Gb","G","G#","Ab","A","A#","Bb","B"];
    public enum ScaleType { Major,NaturalMinor,HarmonicMinor,MelodicMinor }
    public enum ScaleMode { Ionian,Dorian,Phrygian,Lydian,Mixolydian }
    public static bool IsValidChord(string symbol) => ChordSymbol.TryParse(symbol,out _);
    public static List<string> GetScaleNotes(string key,ScaleType type) => MusicTheory.Intervals(type).Select(i=>MusicTheory.Note(MusicTheory.Pitch(key)+i,MusicTheory.PreferFlats(key))).ToList();
    public static string ConvertChordToNashville(string chord,string key,ScaleType type=ScaleType.Major) => MusicTheory.Nashville(chord,key,type);
    public static string Transpose(string chord,int steps) => MusicTheory.Transpose(chord,steps);
    public static string Transpose(string chord,TranspositionParameters parameters)
    {
        if(parameters.SourceScaleType!=parameters.TargetScaleType || parameters.SourceMode!=parameters.TargetMode)
            throw new NotSupportedException("Transposition preserves chord quality; reharmonisation must be a separate operation.");
        return MusicTheory.Transpose(chord,MusicTheory.Pitch(parameters.TargetKey)-MusicTheory.Pitch(parameters.SourceKey),MusicTheory.PreferFlats(parameters.TargetKey));
    }
    public static string TransposeNashville(string chord,int steps) =>
        ChordSymbol.TryParse(chord,out var parsed) && parsed.Nashville ? chord : throw new ArgumentException("Invalid Nashville chord.");
    public static string GuessKey(string[] chords) => MusicTheory.GuessKey(chords);
}
