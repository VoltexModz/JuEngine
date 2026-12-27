# JuEngine 0.8.2 für Windows x64

Das Release vollständig entpacken und JuLab.exe doppelt anklicken. Die mitgelieferte .NET-Laufzeit genügt. Die Grafiken, Klänge und Karten müssen neben der EXE im Ordner assets bleiben.

## Mit eigener STG spielen

Ziehe deine unveränderte **BeetleJu.stg** auf **JuLab.exe** oder in das offene Spiel. Für den automatischen Start kannst du sie auch unter `assets/original/BeetleJu.stg` oder neben der EXE ablegen. Du musst das Archiv weder entpacken noch umbenennen, wenn du es auf die Anwendung ziehst. Beim Wechsel im Fenster merkt sich JuEngine den lokalen Dateipfad. Eine gespeicherte Moduswahl kannst du mit F2 ändern.

Wähle im Archivmenü **Spiel starten**, dann mit den Pfeiltasten die Karte und bestätige mit Enter. F1 öffnet dort das Lexikon. F2 öffnet die Optionen. **Paket wechseln** bietet Original, Hybrid und Modern. Fortschritt und Einstellungen bleiben je Modus getrennt.

Ohne Archiv startet **Modern** mit drei eigenen Höhlen. **Original** liest Grafiken, Klänge und 36 Karten aus deinem Archiv. **Hybrid** bietet diese Karten zusammen mit drei neuen Karten im modernen Stil. Für einen festen Startmodus verwende `--assets=original`, `--assets=hybrid` oder `--assets=modern`. Mit `--archive="D:\Spiele\BeetleJu.stg"` kannst du einen Dateipfad angeben.

## Neu in 0.8.2

Im Originalmodus startet jede Karte mit acht Granaten. Spray und Zeitbomben musst du zuerst einsammeln. Die Tasten 1 bis 3 wählen einen gefüllten Platz. Beim Loslassen von Enter wird zur nächsten verfügbaren Waffe gewechselt. Leere Plätze werden übersprungen. Der Bohrer auf 4 bleibt eine JuEngine-Erweiterung.

Die Kamera bewegt sich erst, wenn der Käfer den mittleren Bereich verlässt. Das Bild zieht dann nach. Esc hält die Kamera und die Spieleranimation an. Der Originalmodus liest Lauf-, Dreh-, Schiebe- und Ausrüstungsbilder direkt aus deinem Archiv.

## Spielen

- Gegner besiegen und Energie behalten. Schätze erhöhen die Punktzahl, Cola schützt zeitweise.
- Pfeile oder WASD bewegen und graben. Mit Richtung und Leertaste das gewählte Werkzeug einsetzen.
- 1 wirft eine Granate, 2 setzt das Spray ein, 3 legt eine Zeitbombe. Abstand von Explosionen halten.
- 4 aktiviert den wiederaufladbaren Bohrer. Er trifft ein Nachbarfeld und kann innere Wände, Felsen oder Gegner entfernen. Er verbraucht keine Munition.
- Esc oder P pausiert, R startet neu, F11 schaltet die Anzeige um. Bild auf und Bild ab blättern in der Levelauswahl.
- Erfolge, Bestzeiten und Optionen liegen je Modus unter %LOCALAPPDATA%/JuEngine/0.8. Fortsetzen startet am Levelanfang. Die Testläufe im Editor zählen nicht für die Bestenliste.

Die Physik, Gegnerbewegungen, Balance und Zeitmessung gehören zur neuen öffentlichen Simulation. Sie weichen vom historischen Spiel und der bisherigen lokalen Referenz ab.
