using System.IO;
using ChordSheetConverter;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using static ChordSheetConverter.CChordSheetLine;

int passed = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); passed++; }
string directory = Path.Combine(Path.GetTempPath(), "ChordSheetTests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
try
{
    string template = Path.Combine(directory, "template.docx"), output = Path.Combine(directory, "output.docx");
    using (var doc = WordprocessingDocument.Create(template, WordprocessingDocumentType.Document))
    {
        var part = doc.AddMainDocumentPart();
        part.Document = new Document(new Body(
            new Paragraph(new Run(new RunProperties(new Bold()), new Text("Titel: {songTi")), new Run(new Text("tle} / {songComposer} / {songTitle}"))),
            new Table(new TableProperties(), new TableGrid(new GridColumn()), new TableRow(new TableCell(new Paragraph(new Run(new Text("{songBody}")))))),
            new Paragraph(new Run(new Text("After"))), new SectionProperties()));
    }
    string error = CDocxFormatter.ReplaceInTemplate(template, output, new CDocxFormatter { Title = "A & B", Composer = "Someone" },
        [new(EnLineType.TextLineVerse, "2026 Hello"), new(EnLineType.Unknown, "Keep unknown")]);
    Check(error == "", error);
    using (var doc = WordprocessingDocument.Open(output, false))
    {
        Check(!new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).Any(), "Invalid XML after replacement");
        var body = doc.MainDocumentPart!.Document.Body!;
        Check(body.Elements<Paragraph>().First().InnerText == "Titel: A & B / Someone / A & B", "Lost surrounding or repeated placeholder text");
        Check(body.Descendants<TableCell>().First().InnerText == "2026 HelloKeep unknown", "Body moved out of table");
        Check(body.LastChild is SectionProperties, "Section properties are not last");
        Check(body.Descendants<Bold>().Any(), "Existing formatting lost");
        Check(!body.Descendants<VerticalTextAlignment>().Any(), "Lyrics digits became superscript");
    }
    byte[] original = File.ReadAllBytes(output);
    Check(CDocxFormatter.ReplaceInTemplate(output, output, new CDocxFormatter(), []) != "", "Template can overwrite itself");
    Check(File.ReadAllBytes(output).SequenceEqual(original), "Failed export damaged existing file");
    string suppliedTemplate = Path.Combine(AppContext.BaseDirectory, "Template1.docx");
    if (!File.Exists(suppliedTemplate)) suppliedTemplate = Path.GetFullPath("Template1.docx");
    error = CDocxFormatter.ReplaceInTemplate(suppliedTemplate, output, new CDocxFormatter { Title="Song", Composer="Composer" }, [new(EnLineType.TextLineVerse,"Hello")]);
    Check(error == "", error);
    using (var doc = WordprocessingDocument.Open(output, false)) Check(!new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).Any(), "Supplied template export invalid");
    Console.WriteLine($"PASS: {passed} regression assertions");
}
finally { Directory.Delete(directory, recursive: true); }
