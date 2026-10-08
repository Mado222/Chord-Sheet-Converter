# Umsetzung: gemeinsames Songmodell

Die Änderungen liegen lokal auf dem Branch codex/song-model. Sie wurden schrittweise implementiert und geprüft.

## Commit-Schritte

1. d7e0a55 — DOCX-Ausgabe reparieren und PDF-Konvertierung isolieren.
2. 5e72ae4 — Gemeinsames Songmodell, Format-Codecs und musikalische Transformationen einführen.
3. 8ba15a4 — Bestehende Konverter und DOCX-Ausgabe auf das Songmodell umstellen.
4. 7e44576 — Oberfläche, Einstellungen, Undo und abbrechbare Stapelverarbeitung integrieren.
5. Abschließender Commit — Randfälle absichern, überholte Abhängigkeiten entfernen und Dokumentation aktualisieren.

Der Bericht ANALYSE.md beschreibt den Ausgangszustand vor diesen Änderungen.

## Gemeinsamer Ablauf

~~~text
Quelldatei / Texteingabe
    -> ISongReader
    -> SongDocument
    -> Transposition / Nashville / Metadaten
    -> ISongWriter oder DOCX-Formatter
    -> Zieldatei / optional PDF
~~~

SongDocument enthält Metadaten und typisierte Elemente für Liedzeilen, Abschnitte, Kommentare, Leerzeilen und Umbrüche. Akkorde sind mit Positionen innerhalb des Liedtexts verknüpft. Dadurch müssen die verschiedenen Konverter keine eigenen musikalischen oder strukturellen Zwischenformate mehr pflegen.

Die bisherigen Klassen CChordPro, COpenSong und CUltimateGuitar bleiben als kleine Kompatibilitätsfassaden erhalten. Der SongLineAdapter bedient die ältere Schnittstelle mit CChordSheetLine; die eigentliche Konvertierung arbeitet direkt auf dem gemeinsamen Modell. Musikalische Transformationen erzeugen eine Kopie und lassen die Eingabe unverändert.

## Wichtige Entscheidungen

- Normale Transposition verschiebt Grundton und Slash-Bass und erhält Akkordzusätze. Ein Wechsel zwischen Dur und Moll wäre eine Reharmonisierung; dafür gibt es keine stillschweigende Umdeutung mehr.
- Mollskalen beginnen mit Intervall 0. Nashville berücksichtigt die gewählte Skala, chromatische Töne und Basstöne. Die Bezugstonart wird in den Metadaten festgehalten.
- Unbekannte Direktiven und native OpenSong-Felder werden erhalten. Bei Einschränkungen eines Zielformats erscheinen Warnungen.
- Liedzeilen ohne Akkorde, ungeschlossene Inline-Klammern und Metadaten mit Doppelpunkten bleiben erhalten.
- Bei zu eng benachbarten Akkorden verschiebt die zweizeilige Ausgabe Akkorde und Text gemeinsam. Die Oberfläche weist auf die angepassten Abstände hin.
- DOCX verwendet die Formatvorlagen der Vorlage, einschließlich der korrigierten ChordLine-Namen. Ziffern im Liedtext werden nicht pauschal hochgestellt. Akkordabsätze bleiben mit dem folgenden Textabsatz zusammen.
- Vorlagenplatzhalter dürfen über mehrere Word-Runs verteilt sein. Der Liedkörper wird am tatsächlichen Platzhalter eingefügt, auch innerhalb einer Tabelle.
- Validierte DOCX- und Textausgaben ersetzen das Ziel erst nach erfolgreicher Erstellung. Die Vorlage kann nicht sich selbst überschreiben.
- PDF-Konvertierung verwaltet ausschließlich ihre eigene Word-Instanz beziehungsweise ihren eigenen LibreOffice-Prozess. Andere Word-Prozesse werden nicht beendet.
- Stapelverarbeitung ist abbrechbar, liefert Ergebnisse pro Datei und überschreibt keine vorhandenen Dateien. Bei PDF-Fehlern bleibt das DOCX erhalten.
- Einstellungen werden als Kopie bearbeitet und atomar gespeichert. Beschädigte Einstellungen bleiben erhalten und werden als Warnung gemeldet.
- Der Eingabetext und die Transpositionsparameter lassen sich nach einer musikalischen Transformation gemeinsam zurücksetzen.

Eine vollständige MVVM-Umstellung war für diese Entkopplung nicht erforderlich. Das Modell, die Format-Codecs und der Dateidienst können später unabhängig von der Oberfläche weiterentwickelt werden.

## Abhängigkeiten und Bereinigung

Die Anwendung referenziert direkt nur noch DocumentFormat.OpenXml. Die separaten Referenzen auf Word-Interop, Newtonsoft.Json, Ookii.Dialogs.Wpf und die Packaging-Vorabversion sind entfallen. Einstellungen verwenden System.Text.Json, die Ordnerauswahl den nativen WPF-Dialog. Packaging wird über OpenXML eingebunden.

Überholte Hilfsklassen, ungenutzte Konverterlogik und doppelte Oberflächenhelfer wurden entfernt. Der PDF-Betrachter räumt seine temporären Dateien beim Wechseln beziehungsweise Schließen auf.

## Verifikation

Die ausführbare Regressionstest-Suite umfasst 365 erfolgreiche Prüfungen, darunter:

- Roundtrips und wiederholte Konvertierungen ohne zurückbleibende Metadaten;
- XML-Sonderzeichen, native Felder und leere OpenSong-Inhalte;
- Akkordtransposition über positive und negative Schritte mit erweiterten Akkorden und Slash-Bässen;
- Nashville in Dur und Moll sowie chromatische Stufen;
- Konverter-Schnittstellen, Akkordpositionen und Warnungen bei Formatgrenzen;
- DOCX mit Tabellen, aufgeteilten und mehrfachen Platzhaltern sowie erhaltenem umgebenden Text;
- OpenXML-Validierung mit der mitgelieferten Template1.docx;
- Erhalt vorhandener Dateien bei ungültiger Vorlage und abgebrochener Verarbeitung;
- Stapelverarbeitung, eindeutige Dateinamen und Absatz-Zusammenhalt;
- beschädigte Einstellungen, Kopiersemantik und Speichern;
- WPF-Ereignisse für Transposition, Undo, Nashville und Formatwechsel.

Die WPF-Prüfungen laufen auf einem eigenen STA-Thread mit temporären Einstellungen und Vorlagen, ohne sichtbare Fenster. Der optionale Integrationstest hat außerdem einen echten PDF-Export über Microsoft Word erfolgreich durchgeführt.

~~~powershell
dotnet build SongConverterWPF_net8.sln --artifacts-path artifacts
dotnet run --project Tests/RegressionTests.csproj --artifacts-path artifacts
dotnet run --project Tests/RegressionTests.csproj --artifacts-path artifacts -- --pdf
~~~

Der abschließende Neuaufbau erfolgt ohne Compilerwarnungen oder Fehler. Die Tests werden ausdrücklich mit dotnet run gestartet; dieses Projekt verwendet kein externes Testframework.

Die LibreOffice-Ausgabe wurde in dieser Umgebung nicht ausgeführt. Die Druckansicht eigener Vorlagen sollte zusätzlich mit deren gewünschten Schriftarten und Seitenumbrüchen geprüft werden.

## Weiterentwicklung

Ein neues Format implementiert ISongReader und/oder ISongWriter. Neue Transformationen arbeiten auf SongDocument; die bestehenden Ausgabewege bleiben erhalten. Zusätzliche ChordPro-Direktiven und eine ausdrücklich gewählte Reharmonisierung können später auf dieser Struktur aufbauen.
