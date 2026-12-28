# JuEngine für Windows x64 · Beetle Ju

Im Originalmodus kann ein kurzer Richtungstipp nur die Blickrichtung ändern. Zum Laufen die Taste halten. Auf einem Portal in Ruhe die Aktionstaste drücken, standardmäßig die Leertaste.

Das Release vollständig entpacken und JuLab.exe doppelt anklicken. Die mitgelieferte .NET-Laufzeit genügt. Die Grafiken, Klänge und Karten müssen neben der EXE im Ordner assets bleiben.

## Mit eigener Kopie von Beetle Ju spielen

Für Original und Hybrid brauchst du eine eigene, rechtmäßig erworbene Ausgabe von *Beetle Ju* mit kompatibler STG-Datei. Diese Spieldaten sind im Download nicht enthalten.

Ziehe deine unveränderte **BeetleJu.stg** auf **JuLab.exe** oder in das offene Spiel. Für den automatischen Start kannst du sie auch unter `assets/original/BeetleJu.stg` oder neben der EXE ablegen. Du musst das Archiv weder entpacken noch umbenennen, wenn du es auf die Anwendung ziehst. Beim Wechsel im Fenster merkt sich JuEngine den lokalen Dateipfad. Eine gespeicherte Moduswahl kannst du mit F2 ändern.

Wähle im Archivmenü **Spiel starten**, dann mit den Pfeiltasten die Karte und bestätige mit Enter. F1 öffnet dort das Lexikon. F2 öffnet die Optionen. **Paket wechseln** bietet Original, Hybrid und Modern. Fortschritt und Einstellungen bleiben je Modus getrennt.

Ohne Archiv startet **Modern** mit drei eigenen Höhlen. **Original** liest Grafiken, Klänge und 36 Karten aus deinem Archiv. **Hybrid** bietet diese Karten zusammen mit drei neuen Karten im modernen Stil. Für einen festen Startmodus verwende `--assets=original`, `--assets=hybrid` oder `--assets=modern`. Mit `--archive="D:\Spiele\BeetleJu.stg"` kannst du einen Dateipfad angeben.

## Ausrüstung und Kamera

Im Originalmodus startet jede Karte mit acht Granaten. Spray und Zeitbomben musst du zuerst einsammeln. Die Tasten 1 bis 3 wählen einen gefüllten Platz. Beim Loslassen von Enter wird zur nächsten verfügbaren Waffe gewechselt. Leere Plätze werden übersprungen. Der Bohrer auf 4 bleibt eine JuEngine-Erweiterung.

**Granaten im Originalmodus**  Wähle mit 1 die Granaten und drücke die Leertaste in Blickrichtung auf ein freies oder grabbares Nachbarfeld. Warte den Abwurf ab. Erst dann sinkt der Vorrat. Auf ebenem Boden bleibt die Granate liegen und du kannst sie wieder einsammeln. Am Rand kann sie abrollen und fallen. Der Aufschlag löst zuerst das Zentrum und danach die acht Nachbarfelder aus. Geh vor dem Aufschlag auf Abstand.

**Kettenreaktionen**  Achte auch auf die Gegenstände hinter dem Ziel. Minen und ruhende Flaschen können die Explosion fortsetzen. Hinter einer Stahlwand bist du vor dem direkten Explosionsring geschützt.

**Spray im Originalmodus**  Sammle Spray ein und wähle es mit **2**. Blicke nach links oder rechts und drücke die **Leertaste**. Ein kurzer Druck genügt. Die Ladung wird erst beim Abschuss verbraucht. Das Geschoss fliegt bis zum letzten freien Feld. Auch das Nachbarfeld der Explosion wird getroffen. Halte Abstand zur Wand. Bei gedrückter Taste feuert der Käfer weiter, auch nach einem automatischen Waffenwechsel.

**Zeitbomben im Originalmodus**  Sammle eine Zeitbombe ein, wähle sie mit 3 und drücke die Leertaste. Die Bombe liegt nach der Ablage auf deinem Feld. Dann beginnt die zehnsekündige Zündzeit. Du kannst direkt weglaufen. Auf einer Kante kann die Bombe abrollen und in einen Schacht fallen. Beim Aufprall oder durch eine Explosion in der Nähe kann sie früher zünden. Die Druckwelle läuft waagerecht und senkrecht. Erde bremst sie, feste Wände halten sie auf.

Die Kamera bewegt sich erst, wenn der Käfer den mittleren Bereich verlässt. Das Bild zieht dann nach. Esc hält die Kamera und die Spieleranimation an. Der Originalmodus liest Lauf-, Dreh-, Schiebe- und Ausrüstungsbilder direkt aus deinem Archiv.

## Spielen

- Gegner besiegen und Energie behalten. Schätze erhöhen die Punktzahl, Cola schützt zeitweise.
- Pfeile oder WASD bewegen und graben. Mit Richtung und Leertaste das gewählte Werkzeug einsetzen.
- Mit 1 die Granate, mit 2 das Spray und mit 3 die Zeitbombe auswählen. Zum Einsetzen Richtung und Leertaste drücken. Abstand von Explosionen halten.
- 4 aktiviert den wiederaufladbaren Bohrer. Er trifft ein Nachbarfeld und kann innere Wände, Felsen oder Gegner entfernen. Er verbraucht keine Munition.
- Esc oder P pausiert, R startet neu, F11 schaltet die Anzeige um. Bild auf und Bild ab blättern in der Levelauswahl.
- Erfolge, Bestzeiten und Optionen liegen je Modus unter %LOCALAPPDATA%/JuEngine/0.8. Fortsetzen startet am Levelanfang. Die Testläufe im Editor zählen nicht für die Bestenliste.

Die Physik, Gegnerbewegungen, Balance und Zeitmessung gehören zur neuen öffentlichen Simulation. Sie weichen vom historischen Spiel und der bisherigen lokalen Referenz ab.

## Herkunft und Lizenz

JuEngine ist ein unabhängiges Fanprojekt ohne Verbindung zu OXXO Media oder den damaligen Herausgebern von *Beetle Ju*. Den passenden Quellcode findest du beim [jeweiligen GitHub-Release](https://github.com/VoltexModz/JuEngine/releases).

Copyright © 2026 VoltexModz. Für den eigenen Code und die mitgelieferten Inhalte in `assets/modern/` gilt die [GNU GPL, ausschließlich Version 3](LICENSE) (`GPL-3.0-only`). Deine eigenen Spieldateien sind davon ausgenommen. Die Lizenzen der Drittanbieter stehen in [THIRD_PARTY.md](THIRD_PARTY.md) und im Ordner `licenses`.

## English quick start

Download the Windows x64 ZIP from [Releases](https://github.com/VoltexModz/JuEngine/releases/latest) and extract the whole folder. Start `JuLab.exe` to play three new caves. For the 36 classic levels, drag your own compatible `BeetleJu.stg` onto `JuLab.exe` or put it in `assets/original/`. Keep the archive intact. Press F2 in the main menu to switch modes.
