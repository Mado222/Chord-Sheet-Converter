# Chord Sheet Converter

A Windows WPF application for .NET 8 that reads, transforms and writes chord sheets through a shared song model.

## Features

- Read and write ChordPro, OpenSong XML and plain text sheets with chords above lyrics.
- Export DOCX using your own Word template and named styles.
- Optionally export PDF through Microsoft Word or LibreOffice.
- Transpose by semitones or between keys, including slash bass notes, flats and extended chords.
- Convert to Nashville notation, including minor scales and chromatic degrees.
- Edit song metadata, undo the last musical transformation and convert batches of files.
- Preserve unsupported text and report conversion limitations.

Ordinary transposition preserves chord qualities and uses the same scale type at the destination. Changing between major and minor would require reharmonisation, which is not implemented. Nashville degrees remain relative to the reference key when transposing.

## Build and verify

Run these commands on Windows with a .NET SDK that supports .NET 8:

~~~powershell
dotnet build SongConverterWPF_net8.sln --artifacts-path artifacts
dotnet run --project Tests/RegressionTests.csproj --artifacts-path artifacts
~~~

The regression project is a console assertion suite; run it explicitly instead of using dotnet test. An optional integration check creates a real PDF:

~~~powershell
dotnet run --project Tests/RegressionTests.csproj --artifacts-path artifacts -- --pdf
~~~

Separate build outputs allow an existing application instance to stay open. Start the new build with:

~~~powershell
& ".\artifacts\bin\ChordSheetConverter\debug\ChordSheetConverter.exe"
~~~

DOCX export requires no Office installation. PDF export requires Microsoft Word with COM automation or LibreOffice. LibreOffice is detected in standard Program Files locations; an explicit executable path can also be supplied to CDocxToPdfConverter.

## Workflow

1. Load or paste a chord sheet and select its source format.
2. Use Add Song Info to edit the current song's metadata.
3. Optionally transpose or convert to Nashville notation. Undo restores the previous input and transposition settings.
4. Select the target format. For DOCX, select a template.
5. Convert to inspect the output and save it. Saving a DOCX creates the Word document; its text preview is read-only.
6. Use Batch Processing to queue files, inspect per-file results and cancel a running batch.

Select the source format explicitly. Batch processing accepts .cho, .chopro, .crd, .xml and files without an extension for ChordPro; .xml and files without an extension for OpenSong; and .txt for plain text. The selected source format determines how the content is read, including when file extensions overlap.

## DOCX templates

Include exactly one paragraph containing {songBody} in the document body. It may be inside a table cell. Song paragraphs are inserted at this location. Metadata placeholders may appear multiple times, across Word runs, and in headers or footers; surrounding text and formatting are retained.

Available metadata placeholders:

~~~text
{songTitle}       {songSubTitle}    {songComposer}
{songArtist}      {songLyricist}    {songAuthor}
{songCopyright}   {songAlbum}       {songYear}
{songKey}         {songTime}        {songTempo}
{songDuration}    {songCapo}        {songComment}
~~~

The songAuthor alias uses Composer. The supplied Template1.docx is a starting point.

| Content | Paragraph style |
| --- | --- |
| Default song text | songText |
| Verse lyrics | songTextLineVerse |
| Chorus lyrics | songTextLineChorus |
| Bridge lyrics | songTextLineBridge |
| Verse chords | songChordLineVerse |
| Chorus chords | songChordLineChorus |
| Bridge chords | songChordLineBridge |
| Comments | songComment |
| Section headings | songSectionBegin |
| Section endings | songSectionEnd |

The chord style names use ChordLine, without an extra s. Linked character styles, including the existing Zchn naming convention, are supported for metadata replacements. Use matching monospace fonts, sizes and indents for chord and lyric paragraphs. Chord paragraphs stay with the following lyric paragraph; lyric digits are ordinary text.

Exports are written atomically and checked with the OpenXML validator before replacing the destination. A template cannot overwrite itself. If adjacent chords require more room in a two-line output, lyrics are shifted with their chords and a warning reports the spacing adjustment.

## Settings and output files

Settings are stored under Local AppData; default template and output folders are under Documents. The settings dialog edits a copy and applies it only on Save. Invalid settings produce a warning while preserving the original file.

Batch outputs use valid Windows filenames and numeric suffixes when names already exist. Source files are preserved. If PDF conversion fails, a successfully exported DOCX is kept and the failure appears in the result.

## Code structure

The conversion path is:

~~~text
Input -> ISongReader -> SongDocument -> musical transformation -> ISongWriter / DOCX
~~~

- Domain/SongDocument.cs: metadata, lyrics, chord positions, sections, comments and warnings.
- Domain/SongCodecs.cs: independent ChordPro, OpenSong and plain text readers/writers.
- Domain/MusicTheory.cs: chord parsing, transposition, Nashville notation and key suggestions.
- Domain/SongLineAdapter.cs: compatibility with the existing line-based API.
- CAllConverters.cs and converter facades: format selection and compatibility endpoints.
- SongFileService.cs: file conversion, naming, cancellation and batch export.
- AutomationComboBox.cs: targeted workaround for invalid scroll-pattern providers in closed WPF ComboBoxes on .NET 8.0.31; selection, value and expand/collapse accessibility remain available.
- App.xaml.cs: disconnects UI Automation providers on exit before the WPF dispatcher shuts down, releasing stale client references.
- CDocxFormatter.cs / CDocxToPdfConverter.cs: template rendering and optional PDF conversion.
- Tests/Program.cs: model, conversion, DOCX, settings, batch and WPF regression checks.

New formats can implement ISongReader and ISongWriter independently. Musical transformations clone the model and leave their input unchanged. Unknown native directives are retained in their own format and represented as comments with warnings when needed in another format. OpenSong-specific XML fields survive OpenSong round trips. A ChordPro input containing multiple songs is rejected explicitly.

When exporting OpenSong to another format, warnings name populated native XML fields that cannot be transferred. Empty fields do not produce this warning; fields with attributes or nested elements still count as meaningful. This warning does not stop conversion.

[Implementation notes and commit checkpoints (German)](IMPLEMENTIERUNG.md)

## License

This project is licensed under the [MIT License](https://opensource.org/license/MIT).
