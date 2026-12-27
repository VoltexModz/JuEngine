# JuEngine · A C# engine for Beetle Ju (Beetle Bug)

[**Download the Windows x64 ZIP**](https://github.com/VoltexModz/JuEngine/releases/latest) · [Deutsch](#spielen) · [Controls / Steuerung](START.md)

**Play your own copy of Beetle Ju.** Unzip the Windows release, keep the `assets` folder next to `JuLab.exe`, then drag **`BeetleJu.stg`** from your own legally obtained installation onto **`JuLab.exe`**. The game reads the archive directly. Leave it intact. If you have no compatible archive, double-click the EXE to play JuEngine’s three original caves and try the level editor.

## Why I built JuEngine

I loved playing *Beetle Ju* as a kid. You dig tunnels, shift boulders and try to catch monsters in a blast without getting caught yourself. I wanted to revisit those caves on a modern PC, understand how they worked and build new ones. That’s why I started JuEngine. — VoltexModz

OXXO Media developed [*Beetle Ju*, also known as *Beetle Bug*](https://www.mobygames.com/game/94740/beetle-ju/), for Windows in 2003. [MobyGames lists Intenium GmbH in Germany and Alawar Entertainment and Noviy Disk in Russia](https://www.mobygames.com/game/94740/beetle-ju/releases/). JuEngine is an independent fan project with no affiliation with or endorsement from the original developer or publishers.

## How it works

I used Ghidra locally to study how the old Windows executable handled player actions, then tested individual x86 routines in controlled rooms. JuEngine implements its own simulation in C#. The original executable, decompiled code, private reference data and game assets stay out of the public distribution.

**Original** loads the graphics, audio and 36 maps from the tested archive. **Hybrid** combines those maps with the three new ones and uses the modern art. Both modes require your own compatible archive. Gameplay timing, enemies and physics can still differ from the 2003 game. A completed map in JuEngine demonstrates a playable route, with no guarantee of identical behavior in the older game.

## Grenades and time bombs in the archive campaign

Select grenades with **1**, face an open cell or soft soil, then press **Space**. You can dig the landing cell during the wind-up. The counter changes when the grenade leaves your hand. A grenade at rest can be picked up again. A falling grenade explodes on impact, then the blast reaches adjacent cells. Step away before it lands.

Pick up a time bomb and press **3**, then **Space**. You place it on your current tile. Watch the ten-second fuse and move to cover. Falling, impact and a nearby explosion can change the outcome. Pressure travels along four axes. Earth absorbs part of the blast, breakable walls stop it, and nearby charges can ignite early.

Both weapons advance every 10 ms inside the existing 120 ms world turn. This change is scoped to the Original mode. The modern caves and Hybrid mode retain their own rules.

## Spielen

[**Windows-Version herunterladen**](https://github.com/VoltexModz/JuEngine/releases/latest) · [Steuerung und Hilfe](START.md)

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

## Bewegung und Ausrüstung

Der Originalmodus verbindet vier Bewegungsrichtungen und den Wechsel zwischen freier und gestützter Bewegung mit den Bildfolgen des eigenen Archivs. Die Kamera folgt verzögert. Die drei Vorratsanzeigen reagieren auf Einsammeln und Verbrauch. Am Anfang einer Karte stehen acht Granaten bereit. Beim Loslassen von Enter wechselt die Waffe. Mit 1 bis 3 wählst du einen belegten Platz direkt aus. Der Bohrer auf 4 ist eine Erweiterung.

Sammle Spray ein und wähle es mit **2**. Blicke nach links oder rechts und drücke die **Leertaste**. Ein kurzer Druck genügt. Die Ladung wird erst beim Abschuss verbraucht. Das Geschoss fliegt bis zum letzten freien Feld. Auch das Nachbarfeld der Explosion wird getroffen. Halte Abstand zur Wand. Bei gedrückter Taste feuert der Käfer weiter, auch nach einem automatischen Waffenwechsel.

Zeitbomben legst du mit 3 und der Leertaste auf deinem Feld ab. Sie können beim Aufprall oder durch eine Druckwelle vorzeitig zünden. Spray, Granaten und Zeitbomben laufen im Originalmodus in 10-ms-Schritten. Der übrige Spielzug dauert weiterhin 120 ms. Beim Ausholen wird das Nachbarfeld geprüft. Erst beim Abwurf sinkt der Vorrat. Auf ebenem Boden kannst du die Granate wieder aufnehmen. Beim Aufschlag trifft zuerst das Zentrum, danach folgen die Nachbarfelder. Die Spielgeschwindigkeit, die Auslösung der Animationen, die Flugbahnen und die Wirkung von Boni können vom historischen Spiel abweichen. Modern und Hybrid verwenden weiterhin das bisherige Inventar.

### Explosionen und Kettenreaktionen

Eine normale Explosion trifft zuerst das Zentrum, dann die acht Nachbarfelder im Uhrzeigersinn ab links. Stahl hält stand. Minen, ruhende Flaschen und liegende Granaten können weitere Explosionen auslösen. Eine Zeitbombe zündet verzögert. Zwei Explosionen können den Spieler zweimal treffen. Für einen besiegten Gegner gibt es nur einmal Punkte.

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

## License / Lizenz

Copyright © 2026 VoltexModz. JuEngine’s own code and the starter assets in `assets/modern/` are licensed under the [GNU General Public License, version 3 only](LICENSE) (`GPL-3.0-only`). This grant excludes *Beetle Ju* and all user-supplied game data. Third-party components retain their own licenses. See [THIRD_PARTY.md](THIRD_PARTY.md) and the runtime notices in the Windows package.
