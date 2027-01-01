# Fremde Bibliotheken

Unity kann die meisten dieser Projekte nicht direkt laden: Sie sind in C++ geschrieben oder gehören zu Godot oder einer eigenen Engine. Übernommen ist jeweils der Teil, der im Spiel etwas bewirkt, nach C# oder HLSL übertragen. Die Übertragungen liegen in `Assets/ThirdParty/Ports`, je Ordner mit der Lizenz des Originals.

| Projekt | Lizenz | Übernommen | Im Spiel | Nicht übernommen |
|---|---|---|---|---|
| [FastNoiseLite](https://github.com/Auburn/FastNoiseLite) | MIT | C#-Datei im Original | Landschaft, Form der Krater | |
| [meshoptimizer](https://github.com/zeux/meshoptimizer) | MIT | Programmbibliothek im Editor, dazu zwei Verfahren in C# | Berge vereinfachen, Krater schneller zeichnen | |
| [godot_voxel](https://github.com/Zylann/godot_voxel) | MIT | Graben im Abstandsfeld und Transvoxel-Netz; Tabellen aus dem [Original von Eric Lengyel](https://github.com/EricLengyel/Transvoxel) (MIT) | `Craters`: echte Mulden im Boden | Voxelwelt, Streaming |
| [Jolt Physics](https://github.com/jrouwe/JoltPhysics) | MIT | ein starrer Körper mit Kontakt, Reibung und Einschlafen | `RubbleFlight`: Brocken fliegen, rollen, bleiben liegen | Stöße der Brocken untereinander, Gelenke |
| [Effekseer](https://github.com/effekseer/Effekseer) | MIT | Kraftfelder (Wirbel, Verwirbelung) | `SmokeSwirl`: Rauch und Flammen rollen | Editor, Effektdateien |
| [Terrain3D](https://github.com/TokisanGames/Terrain3D) | MIT | Bodentextur in gedrehten Stücken | `Terrain.shader`: keine Kachelmuster in der Nähe | Geländesystem |
| [WickedEngine](https://github.com/turanszkij/WickedEngine) | MIT | Wellenspektrum und FFT | `OceanSurface`, `Water.shader`: Wellen und Schaum | Engine; die Wellen ändern Licht und Schaum, nicht die Form der Fläche |
| [Recast/Detour](https://github.com/recastnavigation/recastnavigation) | Zlib | Abstand zu Wänden, Wegsuche, gerader Weg | `FlightRoutes`: Drohnen flüchten zwischen Hochhäuser | Flächen sind Rechtecke statt Vielecke |
| [ozz-animation](https://github.com/guillaumeblanc/ozz-animation) | MIT | Mischen von Posen, additive Schichten, Zeitkurven | `JetControlSurfaces`: Ruder, Luftbremse, Flattern | Skelette, Dateiformat |
| [Material Maker](https://github.com/RodZill4/material-maker) | MIT | Rauschen, Risse, Kratzer, Normalen | `RubbleTextures`: Texturen für Schutt | Programm, übrige Knoten |
| [awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills) | Apache 2.0 | Wegweiser und 17 passende Anleitungen | `.claude/skills`, für die KI beim Programmieren | Anleitungen für andere Engines |

## Geprüft
Gleiche Eingaben, Ergebnis mit dem Original verglichen:
- **Jolt:** 6 Fälle mit Fallen und Rollen, Abweichung höchstens etwa 2 cm.
- **meshoptimizer** und **Abstand zu Wänden (Recast):** identisch.
- **ozz-animation:** höchstens 0,0003. **Effekseer:** höchstens 0,006.
- **Material Maker:** gleich, sobald beide dieselbe Zufallszahl benutzen. Die Grafikkarte rundet sie anders.

Ohne Vergleich mit dem Original, nur an Eigenschaften geprüft: Wege (gültig, höchstens 12 % länger als der kürzeste im Raster), Kraternetz (keine Löcher), Wellen (FFT gleich der ausgeschriebenen Summe), Bodentextur (Shader übersetzt).

**Noch nicht in Unity gesehen:** Aussehen und FPS.

## Grenzen
- Krater sind nur sichtbar. Die Kollision benutzt weiter den alten Boden.
- Höchstens 32 Krater und 128 fliegende Brocken, danach wird der älteste ersetzt.
- `hidesInCity` in `DroneBrain` schaltet das Flüchten in die Stadt ab.
- Schutt neu malen: **JetWars → Paint Rubble Textures**.
