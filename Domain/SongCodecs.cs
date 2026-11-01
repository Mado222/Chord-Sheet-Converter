using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ChordSheetConverter.Domain;

public sealed class ChordProCodec : ISongReader, ISongWriter
{
    private static readonly Dictionary<string,string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["t"]="title",["st"]="subtitle",["c"]="comment",["ci"]="comment_italic",["cb"]="comment_box",
        ["sov"]="start_of_verse",["eov"]="end_of_verse",["soc"]="start_of_chorus",["eoc"]="end_of_chorus",
        ["sob"]="start_of_bridge",["eob"]="end_of_bridge",["np"]="new_page",["colb"]="column_break",["ns"]="new_song"
    };
    public SongDocument Read(string text)
    {
        if(text.TrimStart().StartsWith('<'))
        {
            try
            {
                var root=XDocument.Parse(text).Root;
                if(root?.Name.LocalName=="song" && root.Elements().Any(e=>e.Name.LocalName=="lyrics"))
                    throw new InvalidDataException("Der Quelltext ist OpenSong-XML. Bitte als Source-Typ OpenSong auswählen. ChordPro verwendet {title: ...} und [C]Liedtext.");
            }
            catch(System.Xml.XmlException) { /* Non-XML lyrics can start with '<'. */ }
        }
        var song=new SongDocument();
        SectionKind section=SectionKind.Verse;
        string label="";
        bool started=false;
        var lines=SongText.Lines(text);
        for(int i=0;i<lines.Length;i++)
        {
            string line=lines[i];
            var directive=Regex.Match(line, @"^\s*\{(?<name>[\w_-]+)(?:\s*:\s*|\s+)?(?<value>.*?)\}\s*$");
            if(!directive.Success)
            {
                song.Nodes.Add(line.Length==0 ? new BlankLine { SourceLine=i+1 } : SongText.ParseInline(line,section) with { SourceLine=i+1 });
                continue;
            }
            string name=directive.Groups["name"].Value.ToLowerInvariant(), value=directive.Groups["value"].Value;
            name=Aliases.GetValueOrDefault(name,name);
            string? property=SongMetadata.Tags.FirstOrDefault(p=>p.Value==name && p.Key!="Comment").Key;
            if(property!=null) { song.Metadata.Set(property,value); continue; }
            if(name=="meta")
            {
                var meta=Regex.Match(value, @"^(\S+)\s+(.*)$");
                string? key=SongMetadata.Tags.FirstOrDefault(p=>p.Value==meta.Groups[1].Value).Key;
                if(meta.Success && key!=null) { song.Metadata.Set(key,meta.Groups[2].Value); continue; }
            }
            switch(name)
            {
                case "new_song":
                    if(started || song.Metadata.Title.Length>0 || song.Nodes.Any(n=>n is not BlankLine))
                        throw new InvalidDataException($"Line {i+1}: multiple songs in one ChordPro file are not supported.");
                    started=true; break;
                case "start_of_verse": case "start_of_chorus": case "start_of_bridge":
                    section=name=="start_of_chorus" ? SectionKind.Chorus : name=="start_of_bridge" ? SectionKind.Bridge : SectionKind.Verse;
                    var attribute=Regex.Match(value, "label\\s*=\\s*([\"'])((?:\\\\.|(?!\\1).)*)\\1");
                    label=attribute.Success ? attribute.Groups[2].Value.Replace("\\\"","\"").Replace("\\\\","\\") : value.Length>0 ? value : section.ToString();
                    song.Nodes.Add(new SectionStart(section,label) { SourceLine=i+1 }); break;
                case "end_of_verse": case "end_of_chorus": case "end_of_bridge":
                    song.Nodes.Add(new SectionEnd(section,label) { SourceLine=i+1 }); section=SectionKind.Verse; label=""; break;
                case "comment": case "comment_italic": case "comment_box": case "highlight":
                    song.Nodes.Add(new CommentLine(value) { SourceLine=i+1 }); break;
                case "new_page": song.Nodes.Add(new PageBreak { SourceLine=i+1 }); break;
                case "column_break": song.Nodes.Add(new ColumnBreak { SourceLine=i+1 }); break;
                default:
                    song.Nodes.Add(new RawDirective(line,SongFormat.ChordPro) { SourceLine=i+1 });
                    song.Warnings.Add(new(i+1,"Preserved unsupported ChordPro directive: " + name)); break;
            }
        }
        return song;
    }
    public string Write(SongDocument song)
    {
        var lines=new List<string>();
        foreach(var tag in SongMetadata.Tags)
            if(song.Metadata.Get(tag.Key).Length>0) lines.Add(tag.Key=="Comment" ? "{meta: comment " + song.Metadata.Comment + "}" : $"{{{tag.Value}: {song.Metadata.Get(tag.Key)}}}");
        SectionKind? active=null;
        void Close() { if(active!=null) { lines.Add("{end_of_" + active.Value.ToString().ToLowerInvariant() + "}"); active=null; } }
        foreach(var node in song.Nodes)
        {
            switch(node)
            {
                case SectionStart s:
                    Close();
                    if(s.Kind==SectionKind.Other) lines.Add("{comment: " + s.Label + "}");
                    else { active=s.Kind; lines.Add("{start_of_" + s.Kind.ToString().ToLowerInvariant() + ": label=\"" + s.Label.Replace("\\","\\\\").Replace("\"","\\\"") + "\"}"); }
                    break;
                case SectionEnd: Close(); break;
                case LyricLine l: lines.Add(SongText.Inline(l)); break;
                case BlankLine: lines.Add(""); break;
                case CommentLine c: lines.Add("{comment: " + c.Text + "}"); break;
                case PageBreak: lines.Add("{new_page}"); break;
                case ColumnBreak: lines.Add("{column_break}"); break;
                case RawDirective r: lines.Add(r.Format==SongFormat.ChordPro ? r.Text : "{comment: " + r.Text + "}"); break;
            }
        }
        Close();
        return string.Join(Environment.NewLine,lines);
    }
}

public sealed class OpenSongCodec : ISongReader, ISongWriter
{
    private static readonly Dictionary<string,string> NativeTags = new(StringComparer.OrdinalIgnoreCase)
    { ["author"]="Composer",["time_sig"]="Time",["subtitle"]="SubTitle" };
    public SongDocument Read(string text)
    {
        var xml=XDocument.Parse(text,LoadOptions.PreserveWhitespace);
        if(xml.Root?.Name.LocalName!="song") throw new InvalidDataException("Expected OpenSong <song> root.");
        var element=xml.Root.Elements().FirstOrDefault(e=>e.Name.LocalName=="lyrics") ?? throw new InvalidDataException("OpenSong input is missing <lyrics>.");
        var song=new SongDocument();
        foreach(var item in xml.Root.Elements().Where(e=>e!=element))
        {
            string? property=NativeTags.GetValueOrDefault(item.Name.LocalName) ?? SongMetadata.Tags.FirstOrDefault(p=>p.Value==item.Name.LocalName).Key;
            if(property!=null) song.Metadata.Set(property,item.Value);
            else song.OpenSongExtensions.Add(item.ToString(SaveOptions.DisableFormatting));
        }
        string lyrics=element.Value.Replace("\r\n","\n");
        // Remove only the wrapper line breaks, not song blank lines.
        if(lyrics.StartsWith('\n')) lyrics=lyrics[1..];
        if(lyrics.EndsWith('\n')) lyrics=lyrics[..^1];
        var lines=SongText.Lines(lyrics);
        SectionKind section=SectionKind.Verse;
        for(int i=0;i<lines.Length;i++)
        {
            string line=lines[i];
            if(line=="") { song.Nodes.Add(new BlankLine { SourceLine=i+1 }); continue; }
            var marker=Regex.Match(line, @"^\[(?<tag>[^\]]+)\]$");
            if(marker.Success)
            {
                string id=marker.Groups["tag"].Value;
                section=char.ToUpperInvariant(id[0]) switch { 'V'=>SectionKind.Verse,'C'=>SectionKind.Chorus,'B'=>SectionKind.Bridge,_=>SectionKind.Other };
                string label=section==SectionKind.Other ? id : section + (id.Length>1 ? " " + id[1..] : "");
                song.Nodes.Add(new SectionStart(section,label,id) { SourceLine=i+1 }); continue;
            }
            if(line.StartsWith('.'))
            {
                string lyric="";
                int sourceLine=i+1;
                if(i+1<lines.Length && lines[i+1].StartsWith(' ')) lyric=lines[++i][1..];
                song.Nodes.Add(new LyricLine(lyric,SongText.PositionedChords(line[1..]),section) { SourceLine=sourceLine });
            }
            else if(line.StartsWith(' ')) song.Nodes.Add(new LyricLine(line[1..],[],section) { SourceLine=i+1 });
            else if(line.StartsWith(';')) song.Nodes.Add(new CommentLine(line[1..]) { SourceLine=i+1 });
            else if(line=="---") song.Nodes.Add(new ColumnBreak { SourceLine=i+1 });
            else if(line=="-!!") song.Nodes.Add(new PageBreak { SourceLine=i+1 });
            else
            {
                song.Nodes.Add(new RawDirective(line,SongFormat.OpenSong) { SourceLine=i+1 });
                song.Warnings.Add(new(i+1,"Preserved unrecognised OpenSong line."));
            }
        }
        return song;
    }
    public string Write(SongDocument song)
    {
        var lines=new List<string>();
        foreach(var node in song.Nodes)
        {
            switch(node)
            {
                case SectionStart s:
                    string id=s.Identifier.Length>0 ? s.Identifier : s.Kind==SectionKind.Other ? s.Label :
                        s.Kind.ToString()[0] + new string(s.Label.Where(char.IsDigit).ToArray());
                    lines.Add("[" + id + "]"); break;
                case SectionEnd: break; // OpenSong sections end at the next marker.
                case LyricLine l:
                    var layout=SongText.Layout(l);
                    if(l.Chords.Count>0) lines.Add("." + layout.chords);
                    if(layout.lyrics.Length>0 || l.Chords.Count==0) lines.Add(" " + layout.lyrics);
                    break;
                case CommentLine c: lines.Add(";" + c.Text); break;
                case BlankLine: lines.Add(""); break;
                case PageBreak: lines.Add("-!!"); break;
                case ColumnBreak: lines.Add("---"); break;
                case RawDirective r: lines.Add(r.Format==SongFormat.OpenSong ? r.Text : ";" + r.Text); break;
            }
        }
        var root=new XElement("song");
        foreach(var tag in SongMetadata.Tags)
        {
            string native=tag.Key switch { "Composer"=>"author","Time"=>"time_sig",_=>tag.Value };
            if(song.Metadata.Get(tag.Key).Length>0) root.Add(new XElement(native,song.Metadata.Get(tag.Key)));
        }
        root.Add(new XElement("lyrics","\n"+string.Join("\n",lines)+"\n"));
        foreach(string extension in song.OpenSongExtensions) root.Add(XElement.Parse(extension));
        return new XDeclaration("1.0","UTF-8",null) + Environment.NewLine + root.ToString();
    }
}

public sealed class PlainTextCodec : ISongReader, ISongWriter
{
    public SongDocument Read(string text)
    {
        var song=new SongDocument();
        var lines=SongText.Lines(text);
        SectionKind section=SectionKind.Verse;
        for(int i=0;i<lines.Length;i++)
        {
            string line=lines[i];
            if(line=="") { song.Nodes.Add(new BlankLine { SourceLine=i+1 }); continue; }
            if(line.StartsWith("# "))
            {
                var metadata=Regex.Match(line, @"^# (\w+):\s?(.*)$");
                string? property=SongMetadata.Tags.FirstOrDefault(p=>p.Value.Equals(metadata.Groups[1].Value,StringComparison.OrdinalIgnoreCase)).Key;
                if(metadata.Success && property!=null) { song.Metadata.Set(property,metadata.Groups[2].Value); continue; }
            }
            if(line.StartsWith('[') && line.EndsWith(']'))
            {
                string label=line[1..^1];
                section=label.StartsWith("Chorus",StringComparison.OrdinalIgnoreCase) || label.StartsWith("Refrain",StringComparison.OrdinalIgnoreCase) ? SectionKind.Chorus :
                    label.StartsWith("Bridge",StringComparison.OrdinalIgnoreCase) ? SectionKind.Bridge :
                    label.StartsWith("Verse",StringComparison.OrdinalIgnoreCase) || label.StartsWith("Strophe",StringComparison.OrdinalIgnoreCase) ? SectionKind.Verse : SectionKind.Other;
                song.Nodes.Add(new SectionStart(section,label) { SourceLine=i+1 }); continue;
            }
            var chords=SongText.PositionedChords(line);
            if(chords.Count>0 && chords.All(c=>ChordSymbol.TryParse(c.Symbol,out _)))
            {
                int sourceLine=i+1;
                string lyric="";
                if(i+1<lines.Length && lines[i+1].Length>0 && !lines[i+1].StartsWith('[') &&
                    !SongText.PositionedChords(lines[i+1]).All(c=>ChordSymbol.TryParse(c.Symbol,out _))) lyric=lines[++i];
                song.Nodes.Add(new LyricLine(lyric,chords,section) { SourceLine=sourceLine });
            }
            else song.Nodes.Add(new LyricLine(line,[],section) { SourceLine=i+1 });
        }
        return song;
    }
    public string Write(SongDocument song)
    {
        var lines=SongMetadata.Tags.Where(p=>song.Metadata.Get(p.Key).Length>0).Select(p=>"# " + p.Value + ": " + song.Metadata.Get(p.Key)).ToList();
        foreach(var node in song.Nodes)
        {
            switch(node)
            {
                case SectionStart s: lines.Add("[" + s.Label + "]"); break;
                case SectionEnd: break;
                case LyricLine l:
                    var layout=SongText.Layout(l);
                    if(l.Chords.Count>0) lines.Add(layout.chords);
                    if(l.Lyrics.Length>0 || l.Chords.Count==0) lines.Add(layout.lyrics);
                    break;
                case BlankLine: lines.Add(""); break;
                case CommentLine c: lines.Add(c.Text); break;
                case RawDirective r: lines.Add(r.Text); break;
                case PageBreak: lines.Add("# Page break"); break;
                case ColumnBreak: lines.Add("# Column break"); break;
            }
        }
        return string.Join(Environment.NewLine,lines);
    }
}
