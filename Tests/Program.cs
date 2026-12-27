using System.IO;
using ChordSheetConverter;
using ChordSheetConverter.Domain;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Wpf = System.Windows;
using WpfControls = System.Windows.Controls;
using static ChordSheetConverter.CChordSheetLine;

int passed = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); Interlocked.Increment(ref passed); }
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
    const string formatCheckXml="<?xml version=\"1.0\" encoding=\"UTF-8\"?><song><title>Format check</title><lyrics>[V1]\n.C    G\n Hello world</lyrics></song>";
    bool wrongSourceRejected=false;
    try { all.Convert(CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.OpenSong,formatCheckXml); }
    catch(InvalidDataException ex) { wrongSourceRejected=ex.Message.Contains("OpenSong") && ex.Message.Contains("Source"); }
    Check(wrongSourceRejected,"OpenSong XML selected as ChordPro was silently wrapped as lyric text");
    var correctSource=all.Convert(CAllConverters.FileFormatTypes.OpenSong,CAllConverters.FileFormatTypes.ChordPro,formatCheckXml);
    Check(correctSource.newSong.Contains("{title: Format check}") && correctSource.newSong.Contains("[C]Hello[G] world"),"OpenSong to ChordPro failed with the correct source format");
    Check(chordpro.Read("<3 [C]Music").Chords.Single().Symbol=="C","Non-XML ChordPro lyrics starting with '<' were rejected");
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
    var spacingSong = opensong.Read("<song><lyrics>[C]\n.C\n First line\n.\n Second line\n[V]\n.G\n Third line\n.\n Fourth line</lyrics></song>");
    CDocxFormatter.Export(suppliedTemplate, output, spacingSong);
    using (var doc = WordprocessingDocument.Open(output, false))
    {
        var paragraphs = doc.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().ToList();
        foreach (var (lyricsText, chordStyle, chordText) in new[] {
            ("First line", "songChordLineChorus", "C"), ("Second line", "songChordLineChorus", ""),
            ("Third line", "songChordLineVerse", "G"), ("Fourth line", "songChordLineVerse", "") })
        {
            int position = paragraphs.FindIndex(p => p.InnerText == lyricsText);
            Check(position > 0 && paragraphs[position-1].InnerText == chordText &&
                paragraphs[position-1].ParagraphProperties?.ParagraphStyleId?.Val?.Value == chordStyle &&
                paragraphs[position-1].ParagraphProperties?.KeepNext != null, "Missing or incorrectly styled chord line before " + lyricsText);
        }
        Check(!paragraphs.Any(p => p.InnerText.StartsWith("End Chorus") || p.InnerText.StartsWith("End Verse")), "Section end appeared in DOCX");
        Check(!new OpenXmlValidator(FileFormatVersions.Office2019).Validate(doc).Any(), "Spacing export invalid");
    }
    var closedSections = chordpro.Read("{soc}\n[C]First\nSecond\n{eoc}\n{sov}\nThird\n{eov}");
    var sectionParagraphs = CDocxFormatter.BuildTextBlock(SongLineAdapter.ToLegacy(closedSections));
    Check(!sectionParagraphs.Any(p => p.InnerText.StartsWith("End ")), "Explicit section end appeared in DOCX");
    Check(chordpro.Write(closedSections).Contains("{end_of_chorus}") && chordpro.Write(closedSections).Contains("{end_of_verse}"), "Section endings lost in ChordPro");
    string sourceFile=Path.Combine(directory,"input.cho");
    await File.WriteAllTextAsync(sourceFile,"{title: Test: song}\n[C/E]Hello");
    var fileOptions=new SongFileOptions(CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.OpenSong,"",TransposeSteps:2);
    var fileResult=await SongFileService.ConvertAsync(sourceFile,directory,fileOptions);
    Check(opensong.Read(await File.ReadAllTextAsync(fileResult.OutputPath)).Chords.First().Symbol=="D/F#", "Batch uses wrong transposition");
    var secondFile=await SongFileService.ConvertAsync(sourceFile,directory,fileOptions);
    Check(secondFile.OutputPath!=fileResult.OutputPath && File.Exists(fileResult.OutputPath), "Batch overwrote existing output");
    Check((await File.ReadAllTextAsync(sourceFile)).Contains("[C/E]"), "Batch modified input");
    string wrongSourceDirectory=Path.Combine(directory,"wrong-source");
    Directory.CreateDirectory(wrongSourceDirectory);
    string wrongSourcePath=Path.Combine(wrongSourceDirectory,"opensong.xml");
    await File.WriteAllTextAsync(wrongSourcePath,formatCheckXml);
    bool wrongBatchSourceRejected=false;
    try { await SongFileService.ConvertAsync(wrongSourcePath,wrongSourceDirectory,fileOptions); }
    catch(InvalidDataException ex) { wrongBatchSourceRejected=ex.Message.Contains("OpenSong"); }
    Check(wrongBatchSourceRejected && Directory.GetFiles(wrongSourceDirectory).Length==1 && await File.ReadAllTextAsync(wrongSourcePath)==formatCheckXml,"Batch saved a misleading conversion for an incorrect source format");
    foreach(string fileName in new[] {"chordpro-xml.xml","chordpro-extensionless"})
    {
        string chordproPath=Path.Combine(directory,fileName);
        const string chordproText="{title: ChordPro alternative file name}\n[C/E]Hello";
        await File.WriteAllTextAsync(chordproPath,chordproText);
        var alternativeResult=await SongFileService.ConvertAsync(chordproPath,directory,fileOptions);
        var alternativeSong=opensong.Read(await File.ReadAllTextAsync(alternativeResult.OutputPath));
        Check(alternativeSong.Metadata.Title=="ChordPro alternative file name" && alternativeSong.Chords.First().Symbol=="D/F#","Batch did not use the selected ChordPro source format for " + fileName);
        Check(await File.ReadAllTextAsync(chordproPath)==chordproText,"Batch overwrote its ChordPro input: " + fileName);
    }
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
            var comboNames=new[] {"cbTemplates","cbTransposeSteps","cbSourceKey","cbTartgetKey","cbSourceScaleType","cbTargetScaleType","cbSourceMode","cbTargetMode","cbNashvilleScaleType","cbNashvilleKey"};
            foreach(string name in comboNames)
            {
                var combo=(WpfControls.ComboBox)window.FindName(name);
                var peer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(combo);
                var scroll=peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Scroll);
                Check(scroll==null || scroll is System.Windows.Automation.Provider.IScrollProvider,"Closed ComboBox advertises an invalid scroll provider: " + name);
                var wrapPattern=typeof(System.Windows.Automation.Peers.AutomationPeer).GetMethod("GetWrappedPattern",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                Check(wrapPattern.Invoke(peer,new object[] {System.Windows.Automation.ScrollPatternIdentifiers.Pattern.Id})==null,"UIA scroll wrapper failed for closed ComboBox: " + name);
                Check(peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.ExpandCollapse) is System.Windows.Automation.Provider.IExpandCollapseProvider,"ComboBox lost expand/collapse accessibility: " + name);
                Check(peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Selection) is System.Windows.Automation.Provider.ISelectionProvider,"ComboBox lost selection accessibility: " + name);
            }
            var editableCombo=new AutomationComboBox {IsEditable=true};
            var editablePeer=System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(editableCombo);
            var valueProvider=(System.Windows.Automation.Provider.IValueProvider)editablePeer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Value);
            valueProvider.SetValue("D");
            Check(editableCombo.Text=="D","ComboBox workaround lost editable-value accessibility");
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

            ((WpfControls.CheckBox)window.FindName("cbNashville")).IsChecked=false;
            var sourceFormats=(WpfControls.GroupBox)window.FindName("gbSource");
            var targetFormats=(WpfControls.GroupBox)window.FindName("gbTarget");
            var outputText=(WpfControls.TextBox)window.FindName("txtOut");
            var moveButton=(WpfControls.Button)window.FindName("btMoveTargetToSource");
            var textFormats=new[] {CAllConverters.FileFormatTypes.ChordPro,CAllConverters.FileFormatTypes.UltimateGuitar,CAllConverters.FileFormatTypes.OpenSong};
            foreach(var source in textFormats)
            foreach(var target in textFormats)
            {
                MainWindow.SetSelectedRadioButton(sourceFormats,source);
                MainWindow.SetSelectedRadioButton(targetFormats,target);
                input.Text=all.Convert(CAllConverters.FileFormatTypes.ChordPro,source,"{title: Move test}\n[C/E]Hello [G]world").newSong;
                ((WpfControls.Button)window.FindName("btConvert")).RaiseEvent(new Wpf.RoutedEventArgs(WpfControls.Button.ClickEvent));
                string expected=outputText.Text;
                Check(expected.Contains("Hello"),$"WPF conversion {source} to {target} produced no lyrics");
                moveButton.RaiseEvent(new Wpf.RoutedEventArgs(WpfControls.Button.ClickEvent));
                Check(input.Text==expected && outputText.Text=="",$"Move lost converted text for {source} to {target}");
                Check(MainWindow.GetSelectedEnumValue<CAllConverters.FileFormatTypes>(sourceFormats)==target,"Move selected the wrong source format");
                moveButton.RaiseEvent(new Wpf.RoutedEventArgs(WpfControls.Button.ClickEvent));
                Check(input.Text==expected,"Move with an empty target erased the source");
            }
            window.Close();

            var batch=new winBatchProcessing();
            batch.RaiseEvent(new Wpf.RoutedEventArgs(Wpf.FrameworkElement.LoadedEvent));
            var fileGrid=(WpfControls.DataGrid)batch.FindName("dgvFiles");
            var batchLayout=(WpfControls.Grid)batch.FindName("GridMain");
            batchLayout.Measure(new Wpf.Size(800,228));
            batchLayout.Arrange(new Wpf.Rect(0,0,800,228));
            Check(fileGrid.AllowDrop && fileGrid.IsReadOnly,"Batch grid must accept file drops without cell editors intercepting them");
            Check(fileGrid.ActualHeight>100,"Empty batch grid has no usable drop area");

            Wpf.DragEventArgs RaiseFileDrag(Wpf.RoutedEvent routedEvent,Wpf.IDataObject data,Wpf.DragDropEffects allowed=Wpf.DragDropEffects.Copy)
            {
                // WPF creates these arguments internally during an OLE drag operation.
                var drag=(Wpf.DragEventArgs)Activator.CreateInstance(typeof(Wpf.DragEventArgs),
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,null,
                    new object[] {data,Wpf.DragDropKeyStates.None,allowed,fileGrid,new Wpf.Point(10,10)},null)!;
                drag.RoutedEvent=routedEvent;
                fileGrid.RaiseEvent(drag);
                return drag;
            }
            var dropCases=new[]
            {
                (Format:CAllConverters.FileFormatTypes.ChordPro,Names:new[] {"first.CHO","second.chopro","third.crd","song.XML","extensionless"}),
                (Format:CAllConverters.FileFormatTypes.UltimateGuitar,Names:new[] {"plain.txt"}),
                (Format:CAllConverters.FileFormatTypes.OpenSong,Names:new[] {"song.XML","extensionless"})
            };
            var dropFiles=dropCases.SelectMany(test=>test.Names).Distinct().Select(name=>Path.Combine(directory,name)).ToArray();
            foreach(string path in dropFiles) File.WriteAllText(path,"Test");
            string unsupportedFile=Path.Combine(directory,"unsupported.docx");
            File.WriteAllText(unsupportedFile,"Test");
            var fileData=new Wpf.DataObject(Wpf.DataFormats.FileDrop,dropFiles.Concat(new[] {dropFiles[0],unsupportedFile,Path.Combine(directory,"missing.cho"),directory}).ToArray());
            foreach(var test in dropCases)
            {
                batch.Options=batch.Options with {Source=test.Format};
                batch.FileItems.Clear();
                var drag=RaiseFileDrag(Wpf.DragDrop.PreviewDragOverEvent,fileData);
                Check(drag.Handled && drag.Effects==Wpf.DragDropEffects.Copy,"Supported batch files did not receive copy feedback");
                var drop=RaiseFileDrag(Wpf.DragDrop.PreviewDropEvent,fileData);
                Check(drop.Handled && drop.Effects==Wpf.DragDropEffects.Copy,"Batch file drop was not handled");
                Check(batch.FileItems.Select(item=>Path.GetFileName(item.fileNamePath)).SequenceEqual(test.Names),"Batch drop lost supported files or accepted duplicates/unsupported paths");
                RaiseFileDrag(Wpf.DragDrop.PreviewDropEvent,fileData);
                Check(batch.FileItems.Count==test.Names.Length,"Repeated batch drop added duplicates");
            }
            foreach(var rejectedData in new[] {new Wpf.DataObject(Wpf.DataFormats.Text,"text"),new Wpf.DataObject(Wpf.DataFormats.FileDrop,new[] {unsupportedFile})})
            {
                int count=batch.FileItems.Count;
                var drag=RaiseFileDrag(Wpf.DragDrop.PreviewDragOverEvent,rejectedData);
                var drop=RaiseFileDrag(Wpf.DragDrop.PreviewDropEvent,rejectedData);
                Check(drag.Handled && drag.Effects==Wpf.DragDropEffects.None && drop.Handled && drop.Effects==Wpf.DragDropEffects.None && batch.FileItems.Count==count,"Batch accepted an unsupported drop");
            }
            batch.FileItems.Clear();
            var moveOnlyDrop=RaiseFileDrag(Wpf.DragDrop.PreviewDropEvent,fileData,Wpf.DragDropEffects.Move);
            Check(moveOnlyDrop.Effects==Wpf.DragDropEffects.None && batch.FileItems.Count==0,"Batch must not move the original files");
            batch.Close();
            var dialog=new SettingsWindow(settings); dialog.Settings.DefaultOutputDirectory=directory;
            Check(settings.DefaultOutputDirectory!=dialog.Settings.DefaultOutputDirectory, "WPF settings cancel cannot preserve original");
            dialog.Close();
        }
        catch(Exception ex) { uiFailure=ex; }
    });
    uiThread.SetApartmentState(ApartmentState.STA); uiThread.Start(); uiThread.Join();
    if(uiFailure!=null) throw new Exception("WPF smoke check failed",uiFailure);

    Exception? shutdownFailure=null;
    var shutdownThread=new Thread(()=>
    {
        try
        {
            var app=new App {ShutdownMode=Wpf.ShutdownMode.OnExplicitShutdown};
            Task? automationClient=null;
            int dispatcherShutdownErrors=0;
            void TrackShutdownError(object? sender,System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
            {
                if(e.Exception is InvalidOperationException && e.Exception.TargetSite?.DeclaringType?.FullName=="MS.Internal.Automation.ElementUtil")
                    Interlocked.Increment(ref dispatcherShutdownErrors);
            }
            AppDomain.CurrentDomain.FirstChanceException+=TrackShutdownError;
            try
            {
                app.Startup+=(_,_)=>
                {
                    var button=new WpfControls.Button {Content="Shutdown automation target"};
                    System.Windows.Automation.AutomationProperties.SetAutomationId(button,"ShutdownTarget");
                    var probeWindow=new Wpf.Window {Title="ChordSheet shutdown regression",Content=button,
                        Width=200,Height=100,Left=-10000,Top=-10000,ShowActivated=false,ShowInTaskbar=false};
                    probeWindow.Show();
                    var handle=new System.Windows.Interop.WindowInteropHelper(probeWindow).Handle;
                    automationClient=Task.Run(()=>
                    {
                        try
                        {
                            var root=System.Windows.Automation.AutomationElement.FromHandle(handle);
                            var element=root.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty,"ShutdownTarget"));
                            Check(element!=null && element.Current.Name=="Shutdown automation target","Shutdown probe could not reach its WPF automation provider");
                            app.Dispatcher.BeginInvoke((Action)(()=>app.Shutdown()));
                            bool disconnected=false;
                            for(int attempt=0;attempt<100 && !disconnected;attempt++)
                            {
                                try { _=element!.Current.Name; }
                                catch(System.Windows.Automation.ElementNotAvailableException) { disconnected=true; }
                                Thread.Sleep(10);
                            }
                            Check(disconnected,"Shutdown left a stale UI Automation provider connected");
                        }
                        finally
                        {
                            if(!app.Dispatcher.HasShutdownStarted)
                                app.Dispatcher.BeginInvoke((Action)(()=>app.Shutdown()));
                        }
                    });
                };
                app.Exit+=(_,_)=>Check(!app.Dispatcher.HasShutdownStarted && app.Windows.Count==0,"Automation cleanup must run after windows close and before dispatcher shutdown");
                Check(app.Run()==0,"Application shutdown failed");
                Check(automationClient!=null && automationClient.Wait(TimeSpan.FromSeconds(10)),"Automation client did not finish during shutdown");
                automationClient!.GetAwaiter().GetResult();
                Check(dispatcherShutdownErrors==0,"UI Automation called a dispatcher that was already shutting down");
            }
            finally { AppDomain.CurrentDomain.FirstChanceException-=TrackShutdownError; }
        }
        catch(Exception ex) { shutdownFailure=ex; }
    });
    shutdownThread.SetApartmentState(ApartmentState.STA); shutdownThread.Start(); shutdownThread.Join();
    if(shutdownFailure!=null) throw new Exception("WPF automation shutdown check failed",shutdownFailure);
    Console.WriteLine($"PASS: {passed} regression assertions");
}
finally { Directory.Delete(directory, recursive: true); }
