using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using System.IO;
using System.Text.RegularExpressions;
using static ChordSheetConverter.CChordSheetLine;

namespace ChordSheetConverter;

public class CDocxFormatter : CBasicConverter
{
    public static readonly Dictionary<EnLineType, string> LineTypeToStyleMap = new()
    {
        [EnLineType.Unknown] = "songText", [EnLineType.TextLine] = "songText",
        [EnLineType.CommentLine] = "songComment", [EnLineType.SectionBegin] = "songSectionBegin",
        [EnLineType.SectionEnd] = "songSectionEnd", [EnLineType.TextLineVerse] = "songTextLineVerse",
        [EnLineType.TextLineChorus] = "songTextLineChorus", [EnLineType.TextLineBridge] = "songTextLineBridge",
        [EnLineType.ChordLineVerse] = "songChordLineVerse", [EnLineType.ChordLineChorus] = "songChordLineChorus",
        [EnLineType.ChordLineBridge] = "songChordLineBridge"
    };
    public override Dictionary<string, string> PropertyMapTags => [];
    public override string Build(List<CChordSheetLine> lines) => GetLines(lines);
    public static void Export(string templatePath, string outputPath, Domain.SongDocument song)
    {
        string error = ReplaceInTemplate(templatePath, outputPath, song.Metadata, Domain.SongLineAdapter.ToLegacy(song));
        if (error.Length != 0) throw new IOException(error);
    }
    public override string Write(Domain.SongDocument song)
    {
        Metadata = song.Metadata with { };
        LastWarnings = song.Warnings.ToArray();
        return GetLines(Domain.SongLineAdapter.ToLegacy(song));
    }

    // A failed export never replaces a good document.
    public static string ReplaceInTemplate<T>(string templatePath, string outputPath, T metadata, List<CChordSheetLine> lyrics)
    {
        string? temporary = null;
        try
        {
            if (Path.GetFullPath(templatePath).Equals(Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The output must not overwrite the template.");
            string directory = Path.GetDirectoryName(Path.GetFullPath(outputPath))!;
            Directory.CreateDirectory(directory);
            temporary = Path.Combine(directory, $".{Guid.NewGuid():N}.docx");
            File.Copy(templatePath, temporary);
            using (var doc = WordprocessingDocument.Open(temporary, true))
            {
                var part = doc.MainDocumentPart ?? throw new InvalidDataException("The template has no main document.");
                var document = part.Document ?? throw new InvalidDataException("The template has no document content.");
                var body = document.Body ?? throw new InvalidDataException("The template has no body.");
                var placeholders = body.Descendants<Paragraph>().Where(p => string.Concat(ParagraphTexts(p).Select(t => t.Text)).Contains("{songBody}")).ToArray();
                if (placeholders.Length != 1)
                    throw new InvalidDataException("The template must contain exactly one {songBody} paragraph.");
                var placeholder = placeholders[0];
                foreach (var paragraph in BuildTextBlock(lyrics)) placeholder.InsertBeforeSelf(paragraph);
                placeholder.Remove();
                ReplacePropertiesInDocument(metadata, doc, body);
                foreach (var header in part.HeaderParts) if (header.Header != null) ReplacePropertiesInDocument(metadata, doc, header.Header);
                foreach (var footer in part.FooterParts) if (footer.Footer != null) ReplacePropertiesInDocument(metadata, doc, footer.Footer);
                var error = new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).FirstOrDefault();
                if (error != null) throw new InvalidDataException($"Invalid DOCX: {error.Description} ({error.Path?.XPath})");
                document.Save();
            }
            File.Move(temporary, outputPath, overwrite: true);
            temporary = null;
            return "";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or OpenXmlPackageException)
        { return ex.Message; }
        finally { if (temporary != null && File.Exists(temporary)) File.Delete(temporary); }
    }

    public static List<Paragraph> BuildTextBlock(List<CChordSheetLine> lines)
    {
        var paragraphs = new List<Paragraph>();
        for (int index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.LineType is EnLineType.xmlElement or EnLineType.xmlTagOpenTag or EnLineType.xmlTagClosingTag or EnLineType.SectionEnd) continue;
            if (line.LineType is EnLineType.PageBreak or EnLineType.ColumnBreak)
            {
                paragraphs.Add(new Paragraph(new Run(new Break { Type = line.LineType == EnLineType.PageBreak ? BreakValues.Page : BreakValues.Column })));
                continue;
            }
            if (line.LineType is EnLineType.TextLine or EnLineType.TextLineVerse or EnLineType.TextLineChorus or EnLineType.TextLineBridge &&
                (index == 0 || lines[index - 1].LineType is not (EnLineType.ChordLineVerse or EnLineType.ChordLineChorus or EnLineType.ChordLineBridge)))
            {
                var chordType = line.LineType switch
                {
                    EnLineType.TextLineChorus => EnLineType.ChordLineChorus,
                    EnLineType.TextLineBridge => EnLineType.ChordLineBridge,
                    _ => EnLineType.ChordLineVerse
                };
                paragraphs.Add(new Paragraph(new ParagraphProperties(
                    new ParagraphStyleId { Val = LineTypeToStyleMap[chordType] }, new KeepNext()), new Run(new Text(""))));
            }
            string style = LineTypeToStyleMap.GetValueOrDefault(line.LineType, "Standard");
            var properties = new ParagraphProperties(new ParagraphStyleId { Val = style });
            if (line.LineType is EnLineType.ChordLineVerse or EnLineType.ChordLineChorus or EnLineType.ChordLineBridge &&
                index + 1 < lines.Count && lines[index + 1].LineType is EnLineType.TextLine or EnLineType.TextLineVerse or EnLineType.TextLineChorus or EnLineType.TextLineBridge)
                properties.KeepNext = new KeepNext();
            paragraphs.Add(new Paragraph(properties,
                new Run(new Text(line.Line) { Space = SpaceProcessingModeValues.Preserve })));
        }
        return paragraphs;
    }

    public static void ReplacePropertiesInDocument<T>(T metadata, WordprocessingDocument doc, OpenXmlCompositeElement element)
    {
        var values = typeof(T).GetProperties().Where(p => p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0)
            .ToDictionary(p => "song" + p.Name, p => p.GetValue(metadata) as string ?? "");
        if (values.TryGetValue("songComposer", out var composer)) values["songAuthor"] = composer;
        foreach (var paragraph in element.Descendants<Paragraph>().ToArray())
        {
            string text = string.Concat(ParagraphTexts(paragraph).Select(t => t.Text));
            // Work backwards so replacement lengths cannot invalidate earlier offsets.
            foreach (Match match in Regex.Matches(text, @"\{(song\w+)\}").Cast<Match>().Reverse())
            {
                string name = match.Groups[1].Value;
                if (values.TryGetValue(name, out var value)) ReplaceRange(paragraph, match.Index, match.Length, value, doc, name);
            }
        }
    }
    private static IEnumerable<Text> ParagraphTexts(Paragraph p) => p.Descendants<Text>().Where(t => t.Ancestors<Paragraph>().FirstOrDefault() == p);

    private static void ReplaceRange(Paragraph paragraph, int start, int length, string replacement, WordprocessingDocument doc, string styleName)
    {
        int offset = 0, firstOffset = 0;
        Text? first = null;
        foreach (var text in ParagraphTexts(paragraph).ToArray())
        {
            int end = offset + text.Text.Length;
            if (end > start && offset < start + length)
            {
                int from = Math.Max(0, start - offset), to = Math.Min(text.Text.Length, start + length - offset);
                if (first == null) { first = text; firstOffset = from; }
                text.Text = text.Text[..from] + text.Text[to..];
                text.Space = SpaceProcessingModeValues.Preserve;
            }
            offset = end;
        }
        if (first?.Parent is not Run original) throw new InvalidDataException("Unsupported placeholder location in template.");
        var tail = new Run();
        if (original.RunProperties != null) tail.Append(original.RunProperties.CloneNode(true));
        tail.Append(new Text(first.Text[firstOffset..]) { Space = SpaceProcessingModeValues.Preserve });
        first.Text = first.Text[..firstOffset];
        foreach (var child in original.ChildElements.SkipWhile(c => c != first).Skip(1).ToArray()) { child.Remove(); tail.Append(child); }
        var inserted = new Run();
        if (original.RunProperties != null) inserted.Append(original.RunProperties.CloneNode(true));
        ApplyCharacterStyle(doc, inserted, styleName);
        inserted.Append(new Text(replacement) { Space = SpaceProcessingModeValues.Preserve });
        original.InsertAfterSelf(inserted);
        inserted.InsertAfterSelf(tail);
    }

    private static void ApplyCharacterStyle(WordprocessingDocument doc, Run run, string name)
    {
        var styles = doc.MainDocumentPart?.StyleDefinitionsPart?.Styles;
        var paragraphStyle = styles?.Elements<Style>().FirstOrDefault(s => s.StyleId?.Value == name);
        string? linked = paragraphStyle?.LinkedStyle?.Val?.Value;
        var style = styles?.Elements<Style>().FirstOrDefault(s => s.Type?.Value == StyleValues.Character &&
            (s.StyleId?.Value == name || s.StyleId?.Value == linked || s.StyleId?.Value == name + "Zchn"));
        if (style == null) return;
        run.RunProperties ??= new RunProperties();
        run.RunProperties.RunStyle = new RunStyle { Val = style.StyleId!.Value };
    }
}
