namespace ChordSheetConverter;

// Compatibility entry point; all transposition uses the shared musical implementation.
public static class CTranspose
{
    public static string TransposeChord(string chord,TranspositionParameters parameters) => CScales.Transpose(chord,parameters);
}
