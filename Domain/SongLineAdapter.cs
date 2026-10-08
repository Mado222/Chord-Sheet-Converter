using static ChordSheetConverter.CChordSheetLine;

namespace ChordSheetConverter.Domain;

// Compatibility at the old UI/DOCX boundary; conversions themselves use SongDocument.
public static class SongLineAdapter
{
    public static List<CChordSheetLine> ToLegacy(SongDocument song)
    {
        var result=new List<CChordSheetLine>();
        void Add(EnLineType type,string text,SongNode node) => result.Add(new(type,text) { ModelNode=node, ModelText=text });
        foreach(var node in song.Nodes)
        {
            switch(node)
            {
                case LyricLine l:
                    var layout=SongText.Layout(l);
                    EnLineType chord=l.Section switch { SectionKind.Chorus=>EnLineType.ChordLineChorus,SectionKind.Bridge=>EnLineType.ChordLineBridge,_=>EnLineType.ChordLineVerse };
                    EnLineType text=l.Section switch { SectionKind.Chorus=>EnLineType.TextLineChorus,SectionKind.Bridge=>EnLineType.TextLineBridge,_=>EnLineType.TextLineVerse };
                    if(l.Chords.Count>0) Add(chord,layout.chords,l);
                    if(l.Lyrics.Length>0 || l.Chords.Count==0) Add(text,layout.lyrics,l);
                    break;
                case SectionStart s: Add(EnLineType.SectionBegin,s.Label,s); break;
                case SectionEnd e: Add(EnLineType.SectionEnd,"End " + e.Label,e); break;
                case BlankLine: Add(EnLineType.EmptyLine,"",node); break;
                case CommentLine c: Add(EnLineType.CommentLine,c.Text,c); break;
                case PageBreak: Add(EnLineType.PageBreak,"",node); break;
                case ColumnBreak: Add(EnLineType.ColumnBreak,"",node); break;
                case RawDirective r: Add(EnLineType.CommentLine,r.Text,r); break;
            }
        }
        return result;
    }
    public static SongDocument FromLegacy(List<CChordSheetLine> lines,SongMetadata metadata)
    {
        var song=new SongDocument { Metadata=metadata with {} };
        var seen=new HashSet<SongNode>(ReferenceEqualityComparer.Instance);
        for(int i=0;i<lines.Count;i++)
        {
            var line=lines[i];
            if(line.ModelNode!=null && line.ModelText==line.Line)
            { if(seen.Add(line.ModelNode)) song.Nodes.Add(line.ModelNode); continue; }
            SectionKind section=line.LineType switch
            {
                EnLineType.ChordLineChorus or EnLineType.TextLineChorus=>SectionKind.Chorus,
                EnLineType.ChordLineBridge or EnLineType.TextLineBridge=>SectionKind.Bridge,_=>SectionKind.Verse
            };
            switch(line.LineType)
            {
                case EnLineType.ChordLineVerse: case EnLineType.ChordLineChorus: case EnLineType.ChordLineBridge:
                    string lyrics="";
                    if(i+1<lines.Count && lines[i+1].LineType is EnLineType.TextLine or EnLineType.TextLineVerse or EnLineType.TextLineChorus or EnLineType.TextLineBridge)
                        lyrics=lines[++i].Line;
                    song.Nodes.Add(new LyricLine(lyrics,SongText.PositionedChords(line.Line),section)); break;
                case EnLineType.EmptyLine: song.Nodes.Add(new BlankLine()); break;
                case EnLineType.SectionBegin:
                    SectionKind kind=line.Line.StartsWith("Chor",StringComparison.OrdinalIgnoreCase) ? SectionKind.Chorus :
                        line.Line.StartsWith("Bri",StringComparison.OrdinalIgnoreCase) ? SectionKind.Bridge : SectionKind.Verse;
                    song.Nodes.Add(new SectionStart(kind,line.Line)); break;
                case EnLineType.SectionEnd: song.Nodes.Add(new SectionEnd(section,line.Line)); break;
                case EnLineType.CommentLine: song.Nodes.Add(new CommentLine(line.Line)); break;
                case EnLineType.PageBreak: song.Nodes.Add(new PageBreak()); break;
                case EnLineType.ColumnBreak: song.Nodes.Add(new ColumnBreak()); break;
                case EnLineType.xmlElement: case EnLineType.xmlTagOpenTag: case EnLineType.xmlTagClosingTag: break;
                default: song.Nodes.Add(new LyricLine(line.Line,[],section)); break;
            }
        }
        return song;
    }
}
