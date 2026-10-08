> Dieser Bericht beschreibt den Ausgangszustand vor der Umsetzung. Die implementierten Änderungen und getesteten Schritte sind in [IMPLEMENTIERUNG.md](IMPLEMENTIERUNG.md) dokumentiert.

# Analyse des Chord Sheet Converters

Stand: 8. Oktober 2026. Untersucht wurden Konverter, Transposition, DOCX-Vorlage, Export, Einstellungen und WPF-Aufrufwege. Der Anwendungscode wurde nicht geändert.

Das Grundprinzip ist sinnvoll: Die Formate werden bereits über eine gemeinsame Zwischendarstellung verbunden, und die Word-Vorlage hält die Gestaltung außerhalb des Programmcodes. Die größten Probleme liegen in unvollständigen Implementierungen, verlorenen Informationen in dieser Zwischendarstellung und fehlerhafter DOCX-Manipulation.

## Prüfung und Aussagegrenzen

- Ein vollständiger Rebuild mit separatem Ausgabeordner war erfolgreich: **0 Fehler, 66 Warnungen an 33 unterschiedlichen Quellcodestellen**. WPF kompiliert Teile doppelt. Verwendet wurde SDK 10.0.401 für das vorhandene Ziel `net8.0-windows`.
- Der erste Build im normalen Ausgabeordner scheiterte an der gesperrten EXE der laufenden Anwendung. Das war kein Kompilierungsfehler im Quellcode. Die laufende Anwendung wurde nicht beendet.
- **52 ausführbare Prüfbeispiele** rufen die tatsächlich gebauten Klassen auf. Das sind Beobachtungsfälle mit positiven Kontrollfällen, keine vollständig grüne Regressionstestsuite.
- Beide DOCX-Vorlagen für die Prüfungen waren vor dem Export mit `OpenXmlValidator(FileFormatVersions.Office2019)` gültig. Die minimale Vorlage bekam beim Export zwei Strukturfehler; die mitgelieferte `Template1.docx` bekam **14 Strukturfehler**.
- WPF-Dialoge, Word-COM und LibreOffice wurden nicht interaktiv ausgeführt. Aussagen zu diesen Abläufen beruhen auf den konkreten Aufrufwegen im Code. Insbesondere wurde der gefährliche Word-Prozessabbruch nicht ausgeführt.

Die reproduzierbaren Prüfdaten liegen außerhalb des Anwendungsprojekts:

- [Beobachtungen als JSON](C:/Users/bijama1/.codex/visualizations/2026/10/08/01a11bb0-812d-7080-b9ba-b65e0f29b526/chord-sheet-review/observations.json)
- [Prüfprogramm](C:/Users/bijama1/.codex/visualizations/2026/10/08/01a11bb0-812d-7080-b9ba-b65e0f29b526/chord-sheet-review/harness/Program.cs)
- [Skript zum erneuten Ausführen](C:/Users/bijama1/.codex/visualizations/2026/10/08/01a11bb0-812d-7080-b9ba-b65e0f29b526/chord-sheet-review/Run-Review.ps1)
- [Buildprotokoll](C:/Users/bijama1/.codex/visualizations/2026/10/08/01a11bb0-812d-7080-b9ba-b65e0f29b526/chord-sheet-review/build.log)

## Befunde mit höchster Priorität

### 1. PDF-Export beendet auch fremde Word-Sitzungen

**Fundstellen:** `CDocxToPdfConverter.cs:94`, `CDocxToPdfConverter.cs:105`.

`KillWinWordProcesses()` sucht sämtliche `WINWORD`-Prozesse und beendet sie. Die Funktion wird nach der Word-Konvertierung im `finally` aufgerufen, sofern die vorherige Bereinigung durchläuft. Damit können auch andere geöffnete Word-Dokumente samt ungespeicherten Änderungen betroffen sein.

**Vorschlag:** Diese globale Bereinigung zuerst entfernen. Dokument, `Documents`-Collection und die selbst erzeugte Word-Anwendungsinstanz in einem verlässlichen `finally` schließen beziehungsweise freigeben. Ein Fehler beim Schließen eines Objekts darf die weitere Bereinigung nicht verhindern. Kein globales Prozess-Kill als Ersatz für korrektes COM-Lebenszyklusmanagement. Vor diesem Fix den PDF-Export über Word nicht als Regressionstest ausführen.

### 2. „Save Target“ kann eine Textdatei mit DOCX-Endung schreiben

**Fundstellen:** `winMain.xaml.cs:436`, `winMain.xaml.cs:634`.

Bei Zieltyp DOCX erzeugt „Convert“ zwar ein Word-Dokument. „Save Target“ nimmt anschließend aber immer `txtOut.Text` und schreibt es mit `File.WriteAllText`. Wird hierfür eine `.docx` gewählt, enthält sie Klartext statt eines Word-Pakets. Bei Auswahl einer vorhandenen Exportdatei kann diese nach der Überschreibbestätigung ersetzt werden.

**Vorschlag:** Textspeicherung und Dokumentexport ausdrücklich getrennt implementieren. Für DOCX denselben Exportdienst aufrufen oder die bereits erzeugte DOCX kopieren. Der Export soll ein Ergebnisobjekt mit Dateipfad liefern, nicht nur einen Text für `txtOut`.

### 3. DOCX-Platzhalter verlieren Text und erzeugen verschachtelte Runs

**Fundstellen:** `CDocxFormatter.cs:354`, insbesondere `:389`, `:395`, `:399`, `:416`.

Aus `Titel: {songTitle} / Autor: {songComposer}` wird im Prüfbeispiel `Test songComposer`. Präfix, Trennzeichen und andere Absatzinhalte verschwinden. `combinedText` wird zwar ersetzt, aber nicht zurückgeschrieben. Stattdessen werden nur die einzelnen Property-Werte angehängt und anschließend sämtliche ursprünglichen Textknoten entfernt.

Zusätzlich wählt `FindSuitableParentFromParagraph` den ersten `Run` als Elternknoten. Darunter wird ein weiterer `Run` angehängt. Das erzeugt ungültiges WordprocessingML. Derselbe Fehler betrifft Tabellen in Kopf- und Fußzeilen.

**Vorschlag:** Platzhalter als Textbereiche über bestehende Runs hinweg ersetzen und die übrigen Bereiche mit ihrer Formatierung erhalten. Neue Runs als Geschwister in den Absatz einfügen. Mehrere, wiederholte und über Run-Grenzen aufgeteilte Platzhalter testen. Bestehende Vorlagen weiter unterstützen; Content Controls wären eine optionale spätere Alternative.

### 4. `{songBody}` wird an die falsche Stelle geschrieben

**Fundstelle:** `CDocxFormatter.cs:74–86`.

Der Platzhalterabsatz wird entfernt und der Song anschließend am Ende des gesamten `Body` angehängt. Im Minimalbeispiel steht der Song hinter dem ursprünglich folgenden Absatz „Nachher“. In beiden geprüften Dokumenten landen Absätze außerdem **nach** dem abschließenden `sectPr`, was der Validator als Strukturfehler meldet. Ein Platzhalter in einer Tabellenzelle würde ebenfalls seinen ursprünglichen Container verlieren.

**Vorschlag:** Neue Absätze vor dem Platzhalter in dessen tatsächlichen Elternknoten einfügen und erst danach den Platzhalter entfernen. `sectPr` muss an seiner vorgesehenen Position bleiben. Fehlender beziehungsweise mehrfach vorhandener Body-Platzhalter braucht eine definierte Fehlermeldung statt stillen Erfolg.

### 5. ChordPro-Transposition verändert keine Akkorde

**Fundstellen:** `CChordPro.cs:422`, `CChordPro.cs:445`, insbesondere `:456`.

Sowohl `Transpose("[C]Hello [G]world", steps: 2)` als auch die Variante mit C→D liefern unverändert `[C]Hello [G]world`.

Der Aufruf `Transpose(chord, parameters)` innerhalb von `TransposeChordProLine` bindet an die geerbte **Text-Transposition**. Die Akkordzeichenfolge `C` enthält keine Klammern und wird unverändert zurückgegeben. Es wird nicht `CScales.Transpose` aufgerufen. Der Parameter `steps` wird außerdem in der ChordPro-Implementierung nicht ausgewertet; Slash-Akkorde passen gar nicht auf deren Regex.

**Vorschlag:** Als unmittelbare Reparatur die Akkordfunktion ausdrücklich über `CScales.Transpose` aufrufen und beide Parametersätze berücksichtigen. Anschließend die Transformation unabhängig vom Eingabeformat auf dem gemeinsamen Modell ausführen.

### 6. Basisimplementierungen liefern leere Ergebnisse für angebotene Funktionen

**Fundstellen:** `CBasicConverter.cs:302`, `CBasicConverter.cs:307`, `CBasicConverter.cs:312`; `CChordPro.cs:199`, `CChordPro.cs:484`; `CUltimateGuitar.cs:7`.

`CChordPro.ExtractChords` ist eine private statische Methode und überschreibt die öffentliche virtuelle Methode nicht. Über `IChordSheetAnalyzer` werden deshalb **null Akkorde** extrahiert. Das beeinflusst auch die Tonarterkennung. Die vorhandenen statischen Nashville-Funktionen überschreiben `ConverToNashville` ebenfalls nicht: Der UI-Aufruf liefert einen leeren Text.

UltimateGuitar implementiert nur `Analyze`. Seine über die gemeinsame Oberfläche aufrufbare Transposition liefert ebenfalls einen leeren Text. Der UI-Handler ersetzt damit die Eingabe. Es gibt zwar einen Undo-Cache, aber die Operation darf nicht erst einen solchen Datenverlust auslösen.

**Vorschlag:** Unvollständige Fähigkeiten nicht mit leerem Text quittieren. Fähigkeiten ausdrücklich modellieren beziehungsweise nicht implementierte Methoden abstrakt machen. Bis zur Implementierung die zugehörigen Aktionen im UI deaktivieren. `ExtractChords` korrekt überschreiben. Die Compilerwarnung CS0114 ist hier ein tatsächlicher Funktionsfehler.

### 7. ChordPro→DOCX verwirft normale Songzeilen

**Fundstellen:** `CChordPro.cs:101–102`, `CChordPro.cs:173–188`; `CDocxFormatter.cs:131`.

Ohne vorheriges `{sov}` oder `{soc}` starten Text- und Akkordzeilen als `Unknown`. DOCX hat dafür keinen Ausgabefall. `[C]Hello` und `Only lyrics` ergeben deshalb einen leeren Songblock. Auch **innerhalb einer Verse** wird eine reine Textzeile ohne Akkordklammern als `Unknown` klassifiziert und verschwindet.

**Vorschlag:** Eine sinnvolle Standardsektion wählen, normale Lyrics dem aktuellen Texttyp zuordnen und unbekannten Inhalt konservativ erhalten. Metadaten und tatsächlich nicht zu druckende Direktiven müssen getrennte Knotentypen sein; ein pauschaler Unknown-Fallback allein reicht dafür nicht.

### 8. OpenSong liest und schreibt XML mit Sonderzeichen falsch

**Fundstellen:** `COpenSong.cs:105`, `COpenSong.cs:48`, `COpenSong.cs:218`, `COpenSong.cs:242`.

`WebUtility.HtmlDecode` decodiert das gesamte Dokument **vor** `XDocument.Parse`. Ein korrektes `<title>Rock &amp; Roll</title>` verursacht dann eine XML-Ausnahme. `&lt;3` in Lyrics wird vorzeitig zu `<3` und scheitert ebenfalls. Beim Export werden Text und Metadaten ohne XML-Escaping in Strings eingesetzt: `Rock & Roll` erzeugt ungültiges XML.

**Vorschlag:** XML direkt parsen; der XML-Parser behandelt Entities bereits korrekt. Den Export über `XDocument`/`XElement` aufbauen. Auch Lyrics als Textinhalt schreiben. Leere Elemente nicht in einer allgemeinen Hilfsfunktion vollständig wegfiltern: Momentan wird ein vorhandenes leeres `<lyrics>` als fehlend behandelt.

### 9. Mollskalen und Akkordqualität sind fehlerhaft

**Fundstellen:** `CScales.cs:67`, `CScales.cs:111`, `CScales.cs:180`, `CScales.cs:313`.

Die Molltabellen beginnen bei A, werden aber relativ zu C verschoben. `GetScaleNotes("A", NaturalMinor)` liefert `F# G# A B C# D E`. Nashville von `Am` in A-Moll ergibt dadurch `3m` statt `1m`.

Die Transposition ändert außerdem Akkordqualitäten pauschal anhand der gewählten Zielskala. Selbst **A-Moll→A-Moll** verwandelt `Am` in `Adim`. Die SourceMode-Einstellung wird nicht für die Tonhöhenberechnung verwendet; Zielmodi bewirken teilweise pauschale Suffixänderungen statt einer nachvollziehbaren Stufenabbildung.

**Vorschlag:** Skalen als Halbtonabstände vom Grundton speichern, etwa Naturmoll `[0, 2, 3, 5, 7, 8, 10]`. Normale Transposition erhält die Akkordqualität und verschiebt Grund- sowie Basston. Eine Umharmonisierung zwischen Dur, Moll oder Modi ist eine eigene Funktion mit separater musikalischer Logik. Die ChordPro-Referenz beschreibt bei Transposition ebenfalls den Erhalt des Suffixes, etwa Am7→Cm7: [ChordPro-Akkordmodell](https://www.chordpro.org/chordpro/chordpro-chords/).

### 10. Slash-Akkorde, b-Vorzeichen und nicht erkannte Akkorde

**Fundstellen:** `CScales.cs:173`, `CScales.cs:245`, `CScales.cs:444`, `CScales.cs:552`; `COpenSong.cs:331`.

Reproduziert:

| Aufruf | Tatsächliches Ergebnis | Erwartung/Ziel |
|---|---|---|
| `Transpose("C/E", 2)` | `D/E` | `D/F#` |
| `Transpose("Bb", 2)` | Ausnahme | `C` |
| `GuessKey(["F", "Bb"])` | `KeyNotFoundException` | gültiger Vorschlag oder kontrolliert kein Vorschlag |
| Nashville `Bb` in F | Ausnahme | `4` |
| OpenSong `.C   Fmaj13   G`, +2 | `.` | gültige Akkorde transponieren; unbekannten Inhalt erhalten/melden |

Die einfache Transposition normalisiert Flats nicht. Slash-Bassnoten bleiben Teil eines ungeänderten Suffixes. Die Akkordvalidierung akzeptiert nur eine sehr kleine Teilmenge der Schreibweisen. Im OpenSong-Extractor führt ein einzelner nicht akzeptierter Akkord dazu, dass die **gesamte** Akkordsammlung leer zurückgegeben und die Akkordzeile anschließend durch einen Punkt ersetzt wird.

**Vorschlag:** Ein gemeinsamer Parser mit Grundton, Suffix und optionalem Basston. Tonhöhen numerisch 0–11 behandeln; Schreibweise erst bei der Ausgabe wählen. Erkennung und Unterstützung der Akkorderweiterung getrennt behandeln. Ein nicht transponierbarer Token muss erhalten bleiben und eine positionsbezogene Warnung liefern. Die ChordPro-Referenz führt beispielsweise Slash-Bassnoten, maj13 und m7b5: [Akkordstruktur und Erweiterungen](https://www.chordpro.org/chordpro/chordpro-chords/).

## Weitere bestätigte Fehler und Einschränkungen

### 11. ChordPro-Export verschiebt und verliert Akkorde

**Fundstelle:** `CChordPro.cs:294–355`.

- Akkordzeile `  C` über `Hello` wird zu `H[C]ello` statt `He[C]llo`: Der letzte Token hat einen Indexfehler.
- `C     G` über `Hi` wird zu `[C]HiG`: Ein Akkord nach dem Lyrics-Ende verliert seine Klammern und wird zum Liedtext.
- Führende Lyrics-Leerzeichen werden mit `Trim()` entfernt; ursprüngliche Akkordanker passen danach nicht mehr.
- Einzelne Chorus- und Bridge-Akkordzeilen werden als Kommentare exportiert. Nur `ChordLineVerse` bekommt in diesem Zweig Akkordklammern.

**Vorschlag:** Akkorde anhand ihrer gespeicherten Lyrics-Offsets einsetzen, einschließlich Offset am Ende der Lyrics. Stringindizes nicht aus einem zweiten Scan der gerenderten Akkordzeile rekonstruieren. Lyrics bei der Konvertierung nicht trimmen.

### 12. Abschnittsverwaltung hängt vom Namen ab und schließt Bridges mehrfach

**Fundstellen:** `CChordPro.cs:249–274`, `CChordPro.cs:357–399`; `COpenSong.cs:248`.

Beim Schließen der Bridge wird `inVerse = false` statt `inBridge = false` gesetzt. Der Prüffall erzeugt wiederholte `{eob}`-Direktiven. Am Dateiende gibt es keinen allgemeinen Abschluss offener Sektionen. SectionEnd wird beim ChordPro-Build nicht als eigener Abschluss behandelt. Zudem wird der Abschnittstyp über Buchstaben im Anzeigenamen erraten: „Verse“, „Chorus“ und „Bridge“ funktionieren nur unter bestimmten Namenskonventionen.

**Vorschlag:** `SectionKind` separat vom frei wählbaren Label speichern. Eine Zustandsmaschine mit genau einer aktuellen Sektion reicht für die vorhandenen Fälle. Leerzeilen dürfen nicht automatisch die semantische Bedeutung eines Abschnittsendes übernehmen. Ein Exporter soll die Sektion an definierten Grenzen und am Dateiende zuverlässig schließen.

### 13. ChordPro-Metadaten und Direktiven sind unvollständig

**Fundstellen:** `CChordPro.cs:16`, `CChordPro.cs:93`; `CBasicConverter.cs:277`.

`{title: One: Two}` verliert alles nach dem zweiten Doppelpunkt. `{subtitle: ...}` wird wegen des Dictionary-Eintrags `subTitle` nicht erkannt; der Export schreibt wiederum `subtitle`. `{t: ...}` und `{artist: ...}` werden ebenfalls nicht als die vorhandenen Metadaten übernommen. Seiten-/Spaltenumbrüche und etliche andere Direktiven werden nicht zu den passenden Modelltypen geparst.

**Vorschlag:** Name und Argument am ersten Trennzeichen teilen; die übrigen Zeichen im Wert erhalten. Eine zentrale Tabelle für lange Namen und Aliase verwenden. Bekannte Metadaten explizit zuordnen, unbekannte Direktiven als solche erhalten und beim Formatwechsel auf nicht übertragbare Informationen hinweisen. Offizielle Namen und Aliase sind hier beschrieben: [ChordPro-Direktiven](https://www.chordpro.org/chordpro/chordpro-directives/).

### 14. Songzustand wird zwischen Operationen geteilt

**Fundstellen:** `CBasicConverter.cs:75`, `COpenSong.cs:140`, `CAllConverters.cs:76`.

`ChordSheetLines` ist statisch. Die Analyse eines weiteren OpenSong-Songs leert und befüllt dieselbe Liste. Im Prüffall zeigt eine zuvor zurückgegebene Liste danach den **neuen** Song. Metadaten werden vor erneuter Analyse nicht zurückgesetzt: Bei demselben ChordPro-Objekt erbt ein Song ohne Titel den Titel des vorherigen Songs. Der Dateiladeweg erzeugt zwar einen neuen Source-Konverter; Copy/Paste und direkte wiederholte Aufrufe sind dadurch nicht abgesichert.

**Vorschlag:** Jeder Parse-Aufruf erzeugt ein eigenes Ergebnis samt Metadaten. Parser brauchen keinen veränderlichen Songzustand. Das verhindert auch spätere Fehler beim Batchbetrieb.

### 15. „Add Song Info“ schreibt die Änderungen nicht zurück

**Fundstellen:** `CAllConverters.cs:86`, `CBasicConverter.cs:229`, `winMain.xaml.cs:422`.

Die Text-Update-Methode ist für alle Formate nur die unveränderte Basisimplementierung. Eine bearbeitete Title-Property liefert weiterhin `{title: Old}` im Eingabetext. Beim nächsten Parse können die alten Tags die Dialogänderungen wieder überschreiben. Der Dialog parst den aktuellen Eingabetext vorher auch nicht zuverlässig in das Metadatenobjekt. Bei UltimateGuitar führt `PropertyMapTags` aus der Basisklasse zu `NotImplementedException`.

**Vorschlag:** Aktuellen Song zunächst parsen, Metadaten in einer bearbeitbaren Kopie ändern und bei erfolgreichem Speichern entweder das Modell weiterverwenden oder den Text über den jeweiligen Writer neu erzeugen. Vorhandene Metadaten im UI aus dem tatsächlich aktuellen Song anzeigen.

### 16. Akkordzeilen können beim Rendern zusammenkleben

**Fundstelle:** `CChordCollection.cs:43`.

Bei überlappenden Akkordbreiten entsteht zum Beispiel `Cmaj7G     F`. Der Renderer berechnet die nächste Position aus dem ursprünglich gewünschten Offset statt aus der tatsächlichen Ausgabeposition. Dadurch werden neben dem fehlenden Trenner auch spätere Abstände falsch.

**Vorschlag:** Semantische Anker unverändert im Modell halten. Für die Darstellung bewusst eine Kollisionsstrategie festlegen: Folgeanker mit Lyrics verschieben, Layout mit gemessenen Positionen erstellen oder eine Warnung ausgeben. Nie zusammengeklebte Akkorde erzeugen. Die vorhandene Vorlage verwendet für Akkord-/Lyrics-Zeilen bereits Consolas; diese konsistente Schriftbasis ist hilfreich und sollte erhalten bleiben.

### 17. Nashville ist in der Oberfläche noch kein durchgängiger Arbeitsweg

**Fundstellen:** `CScales.cs:180`, `CScales.cs:238`, `CScales.cs:482`; `COpenSong.cs:354`.

Zusätzlich zu den oben genannten Interface- und Mollproblemen werden Slash-Bässe nicht numerisch konvertiert (`C/E` wird `1/E`). Flats und nichtdiatonische Grundtöne verursachen Ausnahmen. Eine konvertierte OpenSong-Zeile `.1   5` wird vom eigenen Akkordparser anschließend nicht erkannt. Die Parametersatz-Variante der Nashville-Transposition liefert für numerische Akkorde einen leeren String; die andere Variante verschiebt Stufennummern, obwohl ihr `steps`-Parameter im UI Halbtonschritte bezeichnet.

**Vorschlag:** Nashville als eigene Notationsdarstellung eines Akkords modellieren. Stufenbewegung und Halbtontransposition nicht vermischen. Festlegen, auf welche Referenzskala sich Mollangaben beziehen und wie chromatische Stufen, Bassnoten und Erweiterungen dargestellt werden. Ein normales Verschieben der Songtonart erhält die relativen Stufennummern. Import, DOCX-Ausgabe und erneute Bearbeitung derselben Nashville-Darstellung müssen zusammenpassen.

### 18. DOCX-Formatierung betrifft teilweise die falschen Zeichen

**Fundstelle:** `CDocxFormatter.cs:154–166`, `CDocxFormatter.cs:241`.

Alle Zahlen werden hochgestellt, auch in Lyrics und Kommentaren: `Verse 2026 at 4 am` bekommt hochgestellte `2026` und `4`. Später würde das auch Nashville-Grundtöne betreffen. Gleichzeitig erwartet die README `songChordsLineVerse`, während Code **und mitgelieferte Vorlage** `songChordLineVerse` verwenden. Die vorhandene Vorlage passt hier zum Code, die Dokumentation passt nicht.

**Vorschlag:** Nur erkannte Akkorderweiterungen optional hochstellen. Lyrics und Kommentartext unverändert formatieren. Die tatsächlich unterstützten Platzhalter und Style-IDs zentral definieren und die Dokumentation daraus ableiten. `{songAuthor}` aus der README ist aktuell ebenfalls kein Property-Platzhalter; die vorhandene Vorlage nutzt korrekt `{songComposer}`. Zeichenformatvorlagen über ihren tatsächlichen Link beziehungsweise Typ ermitteln, statt generell `Zchn` an den Namen anzuhängen.

## UI und Betrieb: konkrete Verbesserungen nach den Datenfehlern

Diese Punkte sind durch die Codepfade begründet; sie wurden nicht durch Bedienung des laufenden Fensters verifiziert.

- **Exportfehler kontrolliert anzeigen.** `btConvert_Click` und `btTranspose_Click` haben keine Fehlerbehandlung für Parser-/Dateifehler. Ein ungültiges XML, ein nicht verfügbarer PDF-Konverter oder ein ungültiger Dateiname kann bis zum UI-Ereignis durchschlagen. Eingabe erst ersetzen, wenn die Operation erfolgreich war; Meldung mit Format und Zeilennummer.
- **DOCX und PDF unabhängig anbieten.** `buildDocx` startet immer PDF-Konvertierung. `displayPdf: false` unterdrückt nur die Anzeige. Ein erfolgreiches DOCX soll auch ohne Word/LibreOffice nutzbar bleiben; PDF-Konvertierung und Vorschau als optionale Schritte.
- **Tonartangaben konsistent halten.** OpenSong-Transposition C→D verändert `.C` zu `.D`, lässt `<key>C</key>` aber stehen. Undo stellt nur den Text zurück, während der Advanced-Aufruf die SourceKey-Auswahl ändert. Songtext, Metadaten und Bedienzustand müssen gemeinsam aktualisiert beziehungsweise zurückgenommen werden.
- **Keine erzwungene Dur-Erkennung.** `GuessKey` bewertet im Wesentlichen Grundtöne der Durstufen I/IV/V. Moll, Akkordqualität und enharmonische Äquivalenz bleiben unzureichend berücksichtigt. Bestehende Key-Metadaten zuerst anbieten, Schätzung als editierbaren Vorschlag kennzeichnen. `GuessKey` liefert bei leerem Input `""`, die UI prüft dagegen auf `null`; auch diesen Fallback korrigieren.
- **Dateinamen und Pfade robust behandeln.** `buildDocx` setzt Songtitel direkt als Dateinamen ein. Zeichen wie `:` oder `/` brauchen Bereinigung und einen Fallback auf den Quelldateinamen. `Path.Combine` statt Stringverkettung und anschließendem Ersetzen von `\\`: Die Ersetzung kann UNC-Pfade beschädigen.
- **Einstellungsdialog auf einer Kopie bearbeiten.** Er bindet an das originale Settings-Objekt. Änderungen können beim Fokuswechsel bereits übernommen sein, obwohl danach „Cancel“ geklickt wird. Ordnerauswahl aktualisiert das Modell ohne `INotifyPropertyChanged`, wodurch die Anzeige nicht zuverlässig folgt. Nach erfolgreichem Speichern die Vorlagenliste neu laden.
- **Settings-Datei validieren.** Fehlendes JSON löst Defaults aus, beschädigtes oder unvollständiges JSON dagegen nicht. Defaults zuerst setzen, geladene Werte prüfen, beschädigte Datei als Diagnose erhalten und Einstellungen über temporäre Datei atomar speichern.
- **PDF-Konverter begrenzen.** LibreOffice hat einen fest verdrahteten Pfad, keine Zeitbegrenzung und keine Prüfung von Exitcode/Fehlerausgabe. Ein schon vorhandenes PDF kann als vermeintlicher Erfolg gelten. Ausgabe in einen temporären Ordner konvertieren, neu erzeugte Datei prüfen und erst danach übernehmen. Bei Word für Hintergrundarbeit einen geeigneten STA-Ausführungsweg verwenden und eigene COM-Objekte freigeben; nicht pauschal `Task.Run` um COM-Aufrufe legen.
- **PDF-Fenster zuverlässig schließen.** Sein Closing-Handler bricht jedes Schließen ab und versteckt das Fenster. Dadurch erreicht der gewöhnliche Schließweg `MyPdfViewer.OnClosed` nicht; dessen temporäre Dateibereinigung läuft dort nicht. Beim App-Ende tatsächlich schließen dürfen. Die feste Verzögerung von 500 ms durch einen kontrollierten Lade-/Freigabeablauf ersetzen.
- **Batchstatus ehrlich darstellen.** Die eigentliche Verarbeitung in `StartBatchProcess` ist vollständig auskommentiert. Das Fenster wird erzeugt und versteckt; im untersuchten Hauptfenster gibt es keinen Öffnungsweg. Zuerst gemeinsamen Konvertierungsdienst fertigstellen, dann Batch als Aufrufer ergänzen, mit Status pro Datei, Fortschritt und Abbruch.

## Empfohlene Vereinfachung

Die bestehende Idee einer Zwischenform beibehalten und erweitern. `CChordSheetLine` enthält momentan nur Text und Zeilentyp. Für eine zuverlässige Konvertierung fehlen insbesondere die Verbindung von Lyrics und Akkorden sowie der Abschnittstyp unabhängig vom Label.

```text
OpenSong / ChordPro / UltimateGuitar
                  ↓ Parse
           SongDocument
     Metadata + Sections + Lines
   Lyrics + Akkorde mit Textankern
                  ↓ Transform
     Transposition / Nashville
                  ↓ Write
        OpenSong / ChordPro / DOCX
                  ↓ optional
                PDF
```

Ein überschaubares Modell reicht:

- `SongMetadata`: Titel, Composer, Artist, Tonart, Capo, Tempo usw.; unbekannte Werte bleiben unbekannt.
- `SongSection`: `SectionKind` plus freies Label, etwa `Chorus` und „Refrain 2“.
- `SongLine`: Lyrics plus geordnete `ChordAnchor`-Einträge an Positionen zwischen Textzeichen. Auch mehrere Akkorde am selben Offset und Akkorde nach dem Lyrics-Ende müssen möglich sein.
- `Chord`: Grundton, unverändert erhaltenes Suffix und optionaler Basston; numerische Notation separat behandeln.
- Eigene Knoten für Kommentare, Umbrüche und unbekannte Direktiven; nicht still verwerfen.

Parser und Writer sollten getrennte Verträge haben. UltimateGuitar kann zunächst nur Reader sein; DOCX nur Exporter. Dann zwingt ein gemeinsames Interface sie nicht mehr zu leeren oder sinnlosen `Analyze`, `Transpose` und `Build`-Implementierungen. Ein gemeinsamer Transformationsdienst beseitigt die derzeit je Eingabeformat abweichende Transposition.

Reflection-basierte Kopien sämtlicher Properties und statischer Songzustand entfallen mit einem expliziten Modell. Kleine Tabellen für Metadatennamen und Direktiven sind weiterhin sinnvoll. Die WPF-Oberfläche wird ein Aufrufer dieses Dienstes; eine schrittweise Umstellung auf ViewModels genügt. Ein vollständiger UI-Neubau ist für die Fehlerbehebung nicht erforderlich.

## Umsetzung in sinnvoller Reihenfolge

1. **Daten und fremde Dokumente schützen:** globales Word-Kill entfernen, DOCX-Saveweg korrigieren, fehlende Fähigkeiten deaktivieren oder implementieren, unbekannte Akkorde/Textzeilen erhalten.
2. **DOCX-Vertrag stabilisieren:** Platzhalterersetzung und Body-Einfügeposition reparieren; mit vorhandener Vorlage und einer Minimalvorlage prüfen. XML-Validierung als dauerhafte Exportprüfung etablieren. Microsoft dokumentiert den verwendeten Validator hier: [Word-Dokumente validieren](https://learn.microsoft.com/en-us/office/open-xml/word/how-to-validate-a-word-processing-document).
3. **Musikalischen Kern vereinheitlichen:** Akkordparser, Tonhöhenarithmetik, Slash-Bass und Schreibweise; Transposition erhält Qualität. Dur-/Moll-/Modusumwandlung separat definieren.
4. **Songmodell und Parser schrittweise umstellen:** zuerst ChordPro/OpenSong, dann UG-Abschnittserkennung. XML über XML-API; ChordPro über zentrale Direktiventabelle; kein statischer Zustand.
5. **Bedienung abrunden:** Metadateneditor, einheitliches Undo, optionale PDF-Ausgabe, validierte Einstellungen, Dateipfade und Batchbetrieb.

Sinnvolle dauerhafte Tests prüfen fachliche Eigenschaften statt Implementierungsdetails:

- Halbtontransposition hin und zurück erhält Grund- und Basston sowie das Suffix; 0 und ±12 verändern keine musikalische Bedeutung.
- ChordPro→Modell→ChordPro erhält Lyrics und Akkordanker, einschließlich Randfällen am Zeilenende.
- OpenSong→Modell→OpenSong erhält Sonderzeichen, Metadaten und Zeilenpositionen.
- Wiederholte und parallele Songoperationen beeinflussen einander nicht.
- DOCX-Export erhält Text um Tags, setzt mehrere über Runs verteilte Tags korrekt ein, lässt den Song am Body-Platzhalter und besteht die Schema-Prüfung.
- Nicht unterstützte Akkorde/Direktiven liefern Warnungen und bleiben erhalten.

Erst danach aufräumen: `ClTranspose.cs`, `CFont.cs`, `MyRichTextBox.cs`, doppelte RadioButton-Hilfen und lange auskommentierte Abschnitte auf tatsächlichen Bedarf prüfen. Für die ersten drei Klassen wurden außerhalb ihrer eigenen Definitionen keine Aufrufer gefunden. Die separate `CTranspose`-Implementierung wäre als schnelle Alternative ungeeignet: Sie verwirft vorhandene Erweiterungen zugunsten eines pauschalen harmonisierten Akkordtyps. Außerdem stimmen Assemblyname, Projektname und Solutionname nicht überein, und die Package-Referenz auf `System.IO.Packaging` ist eine Vorabversion. Diese Konsistenz- und Dependency-Aufräumarbeiten folgen sinnvollerweise auf die Funktionsfehler.
