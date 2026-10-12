using System.IO;
using ChordSheetConverter;
using ChordSheetConverter.Domain;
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
    var chordpro = new ChordProCodec();
    var opensong = new OpenSongCodec();
    var plain = new PlainTextCodec();
    var song = chordpro.Read("{t: One: Two}\n{st: Subtitle}\n{artist: Artist}\n{soc: Refrain 2}\n[C/E]Hello [G7/B]world[C]\nOnly lyrics\n{eoc}\n{unknown: preserve}");
    Check(song.Metadata.Title == "One: Two" && song.Metadata.SubTitle == "Subtitle" && song.Metadata.Artist == "Artist", "Metadata aliases/colons lost");
    var lyric = song.Nodes.OfType<LyricLine>().First();
    Check(lyric.Lyrics == "Hello world" && lyric.Chords.Select(c=>c.Offset).SequenceEqual(new[]{0,6,11}), "Wrong chord anchors");
    Check(song.Nodes.OfType<SectionStart>().First().Kind == SectionKind.Chorus, "Section kind lost");
    var moved = MusicTheory.Transpose(song,2,"D");
    Check(moved.Nodes.OfType<LyricLine>().First().Chords.Select(c=>c.Symbol).SequenceEqual(new[]{"D/F#","A7/C#","D"}), "Slash chord transposition failed");
    Check(song.Chords.First().Symbol == "C/E", "Transformation mutated original song");
    var roundtrip = chordpro.Read(chordpro.Write(song));
    Check(roundtrip.Nodes.OfType<LyricLine>().Select(SongText.Inline).SequenceEqual(song.Nodes.OfType<LyricLine>().Select(SongText.Inline)), "ChordPro round trip lost lyrics/anchors");
    Check(roundtrip.Nodes.OfType<RawDirective>().Single().Text == "{unknown: preserve}", "Unknown directive lost");
    Check(SongText.Inline(SongText.ParseInline("[C][G]abc[F]")) == "[C][G]abc[F]", "Same-offset/end chords lost");
    Check(opensong.Read("<song><title>Rock &amp; Roll</title><lyrics> We &lt;3 music &amp; you</lyrics><presentation>V1 C</presentation></song>").Metadata.Title == "Rock & Roll", "XML entities broken");
    var xmlSong = opensong.Read("<song><lyrics> We &lt;3 music &amp; you</lyrics><presentation>V1 C</presentation></song>");
    Check(opensong.Read(opensong.Write(xmlSong)).Nodes.OfType<LyricLine>().First().Lyrics == "We <3 music & you", "XML write escaping broken");
    Check(opensong.Read(opensong.Write(xmlSong)).OpenSongExtensions.Count == 1, "Native XML extension lost");
    Check(opensong.Read("<song><lyrics></lyrics></song>").Nodes.Count > 0, "Empty lyrics rejected");
    Check(opensong.Read("<song><lyrics> Old</lyrics></song>").Nodes.OfType<LyricLine>().Single().Lyrics == "Old", "Wrong first song");
    var oldSong = opensong.Read("<song><lyrics> Old</lyrics></song>");
    opensong.Read("<song><lyrics> New</lyrics></song>");
    Check(oldSong.Nodes.OfType<LyricLine>().Single().Lyrics == "Old", "Shared song state");
    Check(chordpro.Read("[C]New").Metadata.Title == "", "Stale metadata reused");
    Check(plain.Read("[Chorus]\nC     G\nHello world\n").Nodes.OfType<LyricLine>().Single().Section == SectionKind.Chorus, "Plain text sections not recognised");
    foreach(string symbol in new[]{"C/E","Bbmaj13/F","F#m7b5/C#","Ebadd11","G7(b9)","C6/9"})
    for(int steps=-24;steps<=24;steps++)
    {
        string back=MusicTheory.Transpose(MusicTheory.Transpose(symbol,steps),-steps);
        ChordSymbol.TryParse(symbol,out var a); ChordSymbol.TryParse(back,out var b);
        Check(MusicTheory.Pitch(a.Root)==MusicTheory.Pitch(b.Root) && a.Suffix==b.Suffix &&
            (a.Bass==null ? b.Bass==null : MusicTheory.Pitch(a.Bass)==MusicTheory.Pitch(b.Bass!)), "Transpose round trip failed: " + symbol);
    }
    Check(MusicTheory.Transpose("Bb",2)=="C", "Flat transpose failed");
    Check(MusicTheory.Nashville("Am","A",CScales.ScaleType.NaturalMinor)=="1m", "Minor scale has wrong root");
    Check(MusicTheory.Nashville("C/E","C",CScales.ScaleType.Major)=="1/3", "Nashville bass conversion failed");
    Check(MusicTheory.Nashville("Bb","C",CScales.ScaleType.Major)=="b7", "Chromatic Nashville conversion failed");
    Check(MusicTheory.Transpose("1/3",2)=="1/3", "Relative Nashville degree changed");
    Check(MusicTheory.ToNashville(song,"D",CScales.ScaleType.Major).Metadata.Key=="D", "Nashville reference key missing");
    Check(MusicTheory.ToNashville(song,"Am",CScales.ScaleType.NaturalMinor).Metadata.Key=="Am", "Nashville minor reference key duplicated");
    Check(MusicTheory.GuessKey(new[]{"Am","Dm","E7","Am"})=="Am", "Minor key suggestion failed");
    Check(MusicTheory.GuessKey(new[]{"F","Bb","C","F"})=="F", "Flat key suggestion failed");
    var unsupported = MusicTheory.Transpose(chordpro.Read("[C]Hi [Something]there"),2);
    Check(unsupported.Chords.Last().Symbol=="Something" && unsupported.Warnings.Count>0, "Unknown chord lost");
    Check(!SongText.Layout(new LyricLine("abc",new[]{new ChordAnchor("Cmaj7",0),new ChordAnchor("G",1)})).chords.Contains("Cmaj7G"), "Labels glued together");
    Check(new CChordPro().Transpose("[C]Hello [G]world",steps:2)=="[D]Hello [A]world", "ChordPro facade transposition failed");
    Check(new CChordPro().Transpose("[C/E]Hello",new TranspositionParameters {SourceKey="C",TargetKey="D"}).Contains("[D/F#]"), "Advanced transpose failed");
    Check(((IChordSheetAnalyzer)new CChordPro()).ExtractChords("[C]Hi[G]").chords.Count==2, "Interface dispatch lost chords");
    Check(((IChordSheetAnalyzer)new CChordPro()).ConverToNashville("[C/E]Hi", "C").Contains("[1/3]Hi"), "Interface Nashville conversion empty");
    Check(new CUltimateGuitar().Transpose("C G\nHello",steps:2).Contains("D A"), "Plain text transpose empty");
    var all=new CAllConverters();
    const string nativeFields="<song><title>Test</title><lyrics>.C\n Hello</lyrics><presentation>V1 C</presentation><hymn_number/><theme> </theme></song>";
    foreach(var target in new[]{CAllConverters.FileFormatTypes.DOCX,CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.UltimateGuitar})
    {
        var export=all.Convert(CAllConverters.FileFormatTypes.OpenSong,target,nativeFields);
        Check(export.newSong.Contains("Hello") && export.newSong.Contains("C"), "Native XML warning blocked song conversion");
        Check(all.Warnings.Count==1 && all.Warnings[0].Message.Contains("presentation") &&
            !all.Warnings[0].Message.Contains("hymn_number") && !all.Warnings[0].Message.Contains("theme"), "Native XML warning is not specific to populated fields");
    }
    all.Convert(CAllConverters.FileFormatTypes.OpenSong,CAllConverters.FileFormatTypes.DOCX,"<song><lyrics> Hello</lyrics><presentation/><hymn_number> </hymn_number></song>");
    Check(all.Warnings.Count==0,"Empty native XML fields cause an unnecessary warning");
    var nativeRoundtrip=all.Convert(CAllConverters.FileFormatTypes.OpenSong,CAllConverters.FileFormatTypes.OpenSong,nativeFields);
    Check(all.Warnings.Count==0 && nativeRoundtrip.newSong.Contains("<presentation>V1 C</presentation>") &&
        nativeRoundtrip.newSong.Contains("<hymn_number"),"Native XML roundtrip warned or lost fields");
    all.Convert(CAllConverters.FileFormatTypes.OpenSong,CAllConverters.FileFormatTypes.DOCX,"<song><lyrics> Hello</lyrics><custom enabled=\"false\"/><nested><item/></nested></song>");
    Check(all.Warnings.Single().Message.Contains("custom, nested"),"Native XML attributes or child elements are silently omitted");
    var converted=all.Convert(CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.DOCX,"[C]Hello\nOnly lyrics");
    Check(converted.newSong.Contains("Hello") && converted.newSong.Contains("Only lyrics"), "Unsectioned DOCX text lost");
    Check(new COpenSong().Transpose("<song><key>C</key><lyrics>.C\n Hello</lyrics></song>",steps:2).Contains("<key>D</key>"), "Key metadata not updated");
    Check(new COpenSong().Transpose("<song><lyrics>.C   Fmaj13   Unknown\n Hi</lyrics></song>",steps:2).Contains("Unknown"), "Unsupported token erased whole line");
    var adapter=new CChordPro();
    var anchored=adapter.Analyze("[C][G]abc[F]");
    Check(adapter.Build(anchored)=="[C][G]abc[F]", "Legacy adapter lost semantic offsets");
    var info=new CChordPro {Title="New"};
    Check(info.UpdateTags("{title: Old}\n[C]Hi").StartsWith("{title: New}"), "Metadata editor failed to update tags");
    Check(CScales.Transpose("Am",new TranspositionParameters {SourceKey="A",TargetKey="A",SourceScaleType=CScales.ScaleType.NaturalMinor,TargetScaleType=CScales.ScaleType.NaturalMinor})=="Am", "Same-key transpose changed quality");
    var collision=all.Convert(CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.OpenSong,"[Cmaj7][G]abc");
    Check(all.Warnings.Any(w=>w.Message.Contains("Overlapping")), "Layout collision not reported");
    Check(collision.newSong.Contains("Cmaj7 G"), "Overlapping chord labels were glued together");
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
        var body = doc.MainDocumentPart!.Document!.Body!;
        Check(body.Elements<Paragraph>().First().InnerText == "Titel: A & B / Someone / A & B", "Lost surrounding or repeated placeholder text");
        Check(body.Descendants<TableCell>().First().InnerText == "2026 HelloKeep unknown", "Body moved out of table");
        Check(body.LastChild is SectionProperties, "Section properties are not last");
        Check(body.Descendants<Bold>().Any(), "Existing formatting lost");
        Check(!body.Descendants<VerticalTextAlignment>().Any(), "Lyrics digits became superscript");
    }
    byte[] original = File.ReadAllBytes(output);
    Check(CDocxFormatter.ReplaceInTemplate(output, output, new CDocxFormatter(), []) != "", "Template can overwrite itself");
    Check(File.ReadAllBytes(output).SequenceEqual(original), "Failed export damaged existing file");
    string invalidTemplate=Path.Combine(directory,"missing-body.docx");
    using(var doc=WordprocessingDocument.Create(invalidTemplate,WordprocessingDocumentType.Document))
    {
        var part=doc.AddMainDocumentPart(); part.Document=new Document(new Body(new Paragraph(new Run(new Text("No body placeholder")))));
    }
    Check(CDocxFormatter.ReplaceInTemplate(invalidTemplate,output,new CDocxFormatter(),[])!="", "Missing body placeholder silently accepted");
    Check(File.ReadAllBytes(output).SequenceEqual(original), "Invalid template replaced a good export");
    string suppliedTemplate = Path.Combine(AppContext.BaseDirectory, "Template1.docx");
    if (!File.Exists(suppliedTemplate)) suppliedTemplate = Path.GetFullPath("Template1.docx");
    error = CDocxFormatter.ReplaceInTemplate(suppliedTemplate, output, new CDocxFormatter { Title="Song", Composer="Composer" }, [new(EnLineType.TextLineVerse,"Hello")]);
    Check(error == "", error);
    using (var doc = WordprocessingDocument.Open(output, false)) Check(!new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).Any(), "Supplied template export invalid");
    string sourceFile=Path.Combine(directory,"input.cho");
    await File.WriteAllTextAsync(sourceFile,"{title: Test: song}\n[C/E]Hello");
    var fileOptions=new SongFileOptions(CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.OpenSong,"",TransposeSteps:2);
    var fileResult=await SongFileService.ConvertAsync(sourceFile,directory,fileOptions);
    Check(opensong.Read(await File.ReadAllTextAsync(fileResult.OutputPath)).Chords.First().Symbol=="D/F#", "Batch uses wrong transposition");
    var secondFile=await SongFileService.ConvertAsync(sourceFile,directory,fileOptions);
    Check(secondFile.OutputPath!=fileResult.OutputPath && File.Exists(fileResult.OutputPath), "Batch overwrote existing output");
    Check((await File.ReadAllTextAsync(sourceFile)).Contains("[C/E]"), "Batch modified input");
    var wordResult=await SongFileService.ConvertAsync(sourceFile,directory,fileOptions with {Target=CAllConverters.FileFormatTypes.DOCX,Template=suppliedTemplate});
    using(var doc=WordprocessingDocument.Open(wordResult.OutputPath,false))
    {
        Check(!new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).Any(), "Batch DOCX invalid");
        Check(doc.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Any(p=>p.InnerText=="D/F#" && p.ParagraphProperties?.KeepNext!=null),"Chord row may split from its lyrics at page boundary");
    }
    using(var cancelled=new CancellationTokenSource())
    {
        cancelled.Cancel(); bool stopped=false;
        try { await SongFileService.ConvertAsync(sourceFile,directory,fileOptions,cancelled.Token); } catch(OperationCanceledException) { stopped=true; }
        Check(stopped,"Batch ignored cancellation");
    }
    Check(SongFileService.SafeFileName("CON")=="_CON", "Reserved Windows filename not handled");
    Check(SongFileService.SafeFileName("A: B/")=="A_ B_", "Invalid filename characters not handled");
    string settingsPath=Path.Combine(directory,"settings.json");
    await File.WriteAllTextAsync(settingsPath,"{broken");
    var settings=new CustomSettings(settingsPath);
    settings.LoadSettings();
    Check(settings.LoadWarning!=null && (await File.ReadAllTextAsync(settingsPath))=="{broken", "Corrupt settings overwritten or not reported");
    var edited=settings.Copy(); edited.DefaultOutputDirectory=directory;
    Check(settings.DefaultOutputDirectory!=edited.DefaultOutputDirectory, "Editing settings changed original before save");
    edited.SaveSettings();
    var loaded=new CustomSettings(settingsPath); loaded.LoadSettings();
    Check(loaded.DefaultOutputDirectory==directory, "Settings were not saved atomically");
    if(args.Contains("--pdf"))
    {
        string pdf=Path.ChangeExtension(wordResult.OutputPath,"pdf");
        var pdfConverter=new DocxToPdfConverter();
        Check(pdfConverter.IsAvailable,"No Word/LibreOffice available for optional PDF integration test");
        await pdfConverter.ConvertDocxToPdfAsync(wordResult.OutputPath,pdf);
        Check(File.ReadAllBytes(pdf).Take(5).SequenceEqual(System.Text.Encoding.ASCII.GetBytes("%PDF-")),"PDF export produced invalid output");
        Console.WriteLine("PASS: PDF integration export via " + (pdfConverter.IsWordInstalled() ? "Microsoft Word" : "LibreOffice"));
    }
    Exception? uiFailure=null;
    var uiThread=new Thread(()=>
    {
        try
        {
            string uiTemplates=Path.Combine(directory,"templates");
            Directory.CreateDirectory(uiTemplates);
            File.Copy(suppliedTemplate,Path.Combine(uiTemplates,"Template1.docx"));
            var uiSettings=new CustomSettings(Path.Combine(directory,"ui-settings.json")) {DefaultTemplateDirectory=uiTemplates,DefaultOutputDirectory=directory};
            uiSettings.SaveSettings();
            var window=new MainWindow(uiSettings);
            window.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.FrameworkElement.LoadedEvent));
            var input=(System.Windows.Controls.TextBox)window.FindName("txtIn");
            input.Text="[C/E]Hi";
            ((System.Windows.Controls.CheckBox)window.FindName("cbTranspose")).IsChecked=true;
            ((System.Windows.Controls.ComboBox)window.FindName("cbTransposeSteps")).SelectedItem=2;
            ((System.Windows.Controls.TabControl)window.FindName("tabControlTranspose")).SelectedIndex=0;
            ((System.Windows.Controls.Button)window.FindName("btTranspose")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(input.Text=="[D/F#]Hi", "WPF transposition callback failed: " + input.Text);
            ((System.Windows.Controls.Button)window.FindName("btTransposeUndo")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(input.Text=="[C/E]Hi", "WPF undo failed");
            ((System.Windows.Controls.CheckBox)window.FindName("cbTranspose")).IsChecked=false;
            MainWindow.SetSelectedRadioButton((System.Windows.Controls.GroupBox)window.FindName("gbTarget"),CAllConverters.FileFormatTypes.ChordPro);
            Check(!((System.Windows.Controls.TextBox)window.FindName("txtOut")).IsReadOnly,"Changing DOCX target to same-format text left preview readonly");
            input.Text="[C/E]Hi";
            ((System.Windows.Controls.CheckBox)window.FindName("cbNashville")).IsChecked=true;
            ((System.Windows.Controls.ComboBox)window.FindName("cbNashvilleKey")).SelectedItem="C";
            ((System.Windows.Controls.Button)window.FindName("btTranspose")).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(input.Text.Contains("[1/3]Hi"),"WPF Nashville callback failed");
            window.Close();
            var batch=new winBatchProcessing(); batch.Close();
            var dialog=new SettingsWindow(settings); dialog.Settings.DefaultOutputDirectory=directory;
            Check(settings.DefaultOutputDirectory!=dialog.Settings.DefaultOutputDirectory, "WPF settings cancel cannot preserve original");
            dialog.Close();
        }
        catch(Exception ex) { uiFailure=ex; }
    });
    uiThread.SetApartmentState(ApartmentState.STA); uiThread.Start(); uiThread.Join();
    if(uiFailure!=null) throw new Exception("WPF smoke check failed",uiFailure);
    Console.WriteLine($"PASS: {passed} regression assertions");
}
finally { Directory.Delete(directory, recursive: true); }
