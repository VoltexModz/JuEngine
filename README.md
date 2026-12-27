# JuEngine 0.8.2 · Ju Lab

JuEngine ist ein eigenständiges C#-Spiel mit einem Karteneditor und drei eigenen Höhlen. Die öffentliche Simulation hat eigene Regeln für Bewegung, Gegner, Ausrüstung und Explosionen. Sie benötigt keine ältere Ju-Lab-Installation und keine externen Spielprogramme.

## Spielen

[**Windows-Version herunterladen**](https://github.com/VoltexModz/JuEngine/releases/download/v0.8.2/JuEngine-0.8.2-win-x64.zip) · [Steuerung und Hilfe](START.md)

1. Das Windows-ZIP vollständig entpacken. Den Ordner `assets` neben `JuLab.exe` lassen.
2. Für den Originalmodus die eigene **BeetleJu.stg** auf **JuLab.exe** ziehen. Alternativ die Datei unter `assets/original/BeetleJu.stg` oder direkt neben der EXE ablegen. Das Archiv bleibt unverändert.
3. Im Hauptmenü **Spiel starten** wählen. Mit ← und → eine Karte auswählen und mit Enter losspielen.

Auch das offene Fenster akzeptiert die Datei. Beim Wechsel aus einer laufenden Partie fragt das Spiel vor dem Beenden der Runde nach. Ohne Archiv startet die mitgelieferte Kampagne. Über F2 lässt sich das Paket wechseln. Eine ausdrücklich gewählte und gespeicherte Einstellung hat Vorrang vor der automatischen Erkennung. Beim Ziehen auf die EXE hat die übergebene Datei Vorrang.

| Modus | Inhalt | Voraussetzung |
| --- | --- | --- |
| Modern | 3 eigene Karten, eigene Grafik und Musik | Lieferumfang |
| Original | 36 Karten, Spielgrafiken und Ton aus dem lokalen Archiv | Eigene kompatible BeetleJu.stg |
| Hybrid | 39 Karten im modernen Stil | Eigene kompatible BeetleJu.stg |

Der Originalmodus liest Menübilder, Schriften, Spielfiguren, Umgebungen, Instrumente, Musik und Effekte direkt aus deinem lokalen Archiv. Die Darstellung arbeitet mit einer 800 × 600 großen Zeichenfläche und 80-Pixel-Kacheln. Getestet wurde eine STG2-Ausgabe mit 350 Einträgen. Andere Ausgaben können abweichen. Verwende nur vertrauenswürdige eigene Archive.

Alle drei Modi verwenden die eigenständige JuEngine-Simulation. Die Spielregeln, Kameraführung, Animationen, Gegner, Editorfunktionen und gespeicherten Fortschritte unterscheiden sich vom historischen Spiel. Das Atelier verwendet die mitgelieferte Modern-Palette. Diese Version unterstützt keine alten Spielstände. Die Testläufe prüfen erfolgreiche Routen der öffentlichen Simulation.

## Bewegung und Ausrüstung in 0.8.2

Der Originalmodus verbindet vier Bewegungsrichtungen und den Wechsel zwischen freier und gestützter Bewegung mit den Bildfolgen des eigenen Archivs. Die Kamera folgt verzögert. Die drei Vorratsanzeigen reagieren auf Einsammeln und Verbrauch. Am Anfang einer Karte stehen acht Granaten bereit. Beim Loslassen von Enter wechselt die Waffe. Mit 1 bis 3 wählst du einen belegten Platz direkt aus. Der Bohrer auf 4 ist eine Erweiterung.

Die öffentliche Simulation arbeitet weiter mit einem eigenen Zeitschritt. Die Spielgeschwindigkeit, die Auslösung der Animationen, die Flugbahnen und die Wirkung von Boni können vom historischen Spiel abweichen. Modern und Hybrid verwenden weiterhin das bisherige Inventar.

## Build und Tests

Windows x64, .NET 9 SDK und beim ersten Restore Zugriff auf NuGet. Im Wurzelverzeichnis in PowerShell ausführen.

```powershell
dotnet build JuEngine.sln -c Release
dotnet run --project src/JuLab.Game -c Release -- --assets=modern
dotnet test AssetTests/JuLab.AssetTests.csproj -c Release --filter "RequiresOriginalAssets!=true"
dotnet run --project Studio/JuLab.Studio.csproj -c Release
.\tools\build_release.ps1
```

Der letzte Befehl erzeugt ein eigenständiges Paket unter artifacts/JuEngine-win-x64. Für wiederholte Builds per -Destination einen neuen Ordner angeben. Der Quellcode liest keine Daten aus einer privaten Referenzinstallation. Im laufenden Spiel öffnet E das Atelier vom Hauptmenü aus.

### Lokale Abnahme

```powershell
$env:JU_ORIGINAL_STG='D:\Spiele\BeetleJu.stg'
dotnet test AssetTests/JuLab.AssetTests.csproj -c Release --filter "RequiresOriginalAssets=true"
dotnet run --project src/JuLab.Game -c Release -- --assets=original "--archive=$env:JU_ORIGINAL_STG" --verify=artifacts/Original
dotnet run --project src/JuLab.Game -c Release -- --assets=hybrid "--archive=$env:JU_ORIGINAL_STG" --verify=artifacts/Hybrid
```

--verify startet zwei deterministische Läufe je Karte und vergleicht den Endzustand mit der Fensteranwendung. Der Testspieler verwendet dieselben Bewegungen und Werkzeuge wie ein Spieler. Das Prüfverzeichnis kann private Screenshots und Kartennamen enthalten. Nie ins Repository übernehmen.

## Eigene Inhalte und Werkzeuge

Das Kartenatelier verarbeitet LVL2 und JSON. Der Generator erzeugt 31 PNGs, 36 WAV-Effekte, einen Musikloop und drei Karten. Die fertigen Daten liegen im Quellpaket. Zum Neuerzeugen Python 3.12 und tools/requirements.txt verwenden.

```powershell
python -m pip install --only-binary=:all: -r tools/requirements.txt
python tools/generate_modern_assets.py
python tools/generate_modern_assets.py --tile-size 128 --out artifacts/hd/modern
```

## Repository-Prüfung

Nur einen neuen Git-Ordner aus dem Quellpaket verwenden. Zuerst git init und git add ausführen. Anschließend den Index mit .\tools\verify_clean_repo.ps1 prüfen. Optional vergleicht -OriginalDirectory einen privaten Referenzordner und dessen Archiveinträge im Speicher mit den vorgemerkten Dateien. Die Prüfung umfasst keine Historie, keine umgestalteten Inhalte und keine Entscheidung über Nutzungsrechte.

Das Projekt ist unabhängig. Keine fremden Spieldateien oder Musik aus einem STG-Archiv sind enthalten. Verwende nur eigene, zulässige Daten. Lizenzhinweise der verwendeten Bibliotheken stehen in [THIRD_PARTY.md](THIRD_PARTY.md). Eine Projektlizenz wurde noch nicht festgelegt.
