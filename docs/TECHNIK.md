# Technik

Unity 6000.7.1f1, URP, Input System, C#.

## Assemblies
| Assembly | Ordner | Darf benutzen |
|---|---|---|
| `JetWars` | `Assets/Scripts` | Unity, URP, Input System, `FastNoiseLite`, `JetWars.Ports` |
| `JetWars.Editor` | `Assets/Editor` | `JetWars`, `FastNoiseLite`, `JetWars.Ports` |
| `JetWars.Tests` | `Assets/Tests/EditMode` | `JetWars`, `JetWars.Ports`, Test Framework |
| `FastNoiseLite` | `Assets/ThirdParty/FastNoiseLite` | nichts |
| `JetWars.Ports` | `Assets/ThirdParty/Ports` | Unity (Herkunft: `BIBLIOTHEKEN.md`) |

Spielcode kann dadurch nie versehentlich Editor-Code benutzen. Feinere Assemblies pro Bereich kommen erst, wenn M3 die gegenseitigen Zugriffe auflöst.

## Bereiche
- **Core:** `HealthPool` (Lebenspunkte, ohne Unity).
- **Flight:** `JetInputReader` liest Geräte. `JetFlightModel` bekommt nur einen `FlightCommand` und rechnet einen Schritt. Dadurch können auch Tests und später eine KI den Jet fliegen. `FlightEnvelope` enthält die Regeln (Lastgrenze, Wenderate, Widerstand, Strömungsabriss), `PathLoad` misst die G-Last aus der Flugbahn, `VapourRules` entscheidet über Dampf. `JetVapour` und `JetControlSurfaces` zeigen nur an.
- **Combat:** `JetGun`, `JetMissiles` (Aufschaltung, Start, Effekte), `MissileGuidance` (Lenkregeln), `JetBomb` (Atombombe: Abwurf, Fall, Druckwelle gegen Drohnen), `BombRules` (Flugbahn, Reichweite), `Ballistics` (Flugbahn der Kugeln), `JetHealth`, `PracticeTarget`, `DroneBrain`, `EnemyFire`, `FallingWrecks`, `CombatFx` (Mündungsfeuer, Einschläge).
- **Combat/Explosions:** `ExplosionDirector` ist der einzige Eingang und meldet jede Explosion über `Exploded`. Ton und Kamera hören nur darauf. `ExplosionProfile` enthält die Zahlen, `ExplosionFx` macht daraus Partikel, `FxLayers` besitzt die Partikelsysteme. `FireVolumes` zeichnet alle Feuerbälle einer Explosion zusammen als eine Form (Raymarching in einem Kasten, höchstens 10 Explosionen mit je 12 Bällen; die 12 steht auch in `Fireball.hlsl`), `SmokeTowers`, `BlastLights`, `GroundFires` und `BurnMarks` haben feste Plätze. `BlastWaves` schiebt Rauch im Shader zur Seite. Regeln ohne Darstellung: `BlastRules`, `FireRules`, `ExplosionVariant`, `FlashLimiter`, `KillSequence`, `BurnSlots`.
- **Schadenskarte:** `DamageMap` merkt sich Ort, Radius und Stärke (ohne Unity-Darstellung, getestet). `Devastation` gibt sie als Liste plus Raster an die Shader, `Damage.hlsl` liest sie. Heile Gegenden kosten einen Zugriff. Boden (`Terrain.shader`), Häuser und Straßen (`City.shader`) und Bäume (`Foliage.shader`) nutzen dieselbe Karte. `FireShine` verteilt den Feuerschein, `CraterDebris` die Brocken.
- **Krater und Trümmer:** `Craters` rechnet das Netz einer Mulde nebenher auf einem zweiten Thread, die Shader schneiden dort Boden und Straße aus. `RubbleFlight` rechnet die fliegenden Brocken, `SmokeSwirl` die Wirbel im Rauch.
- **Atombombe:** `ExplosionDirector.Detonate` zündet am Boden unter dem Treffer. `MushroomClouds` baut den Pilz aus Partikeln. `Collapse` meldet den Shadern bis zu 8 Orte, `JwCollapse` in `Damage.hlsl` drückt dort die Häuser im Vertex-Shader zusammen (auch Schatten und Tiefe). Bis 75 % des Radius schaltet `Collapse` die Box-Collider ab. Ab dem neunten Ort wächst der nächste vorhandene.
- **Wege der Drohnen:** `FlightRoutes` tastet die Stadt auf 230 m Höhe ab, verteilt auf viele Bilder. `RouteFollower` führt eine Drohne den Weg entlang.
- **World:** Verkehr, Wetter, Luftverkehr, `PerformanceGuard`.
- **Cameras, UI:** Darstellung.
- **Audio:** `AudioBank` enthält alle Dateien, `SoundMix` die Lautstärken der Gruppen, `VoicePool` die Tonquellen für Einzelgeräusche. `MasterOutput` sitzt am Hörer und begrenzt die Summe. Regeln ohne Darstellung: `EchoRules`, `BlastDuck`, `PeakLimiter`, `MixRules`, dazu `BlastRules` für Explosionen (`Reach`: große Feuer klingen weiter weg noch nah).
- **Editor:** erzeugt Welt, Materialien, Prefabs und Szene aus Code.

## Wichtig zu wissen
- Die Szene entsteht durch **JetWars → Build Flight Prototype Scene**. Änderungen von Hand in der Szene gehen beim nächsten Build verloren.
- Farbkorrektur: `WeatherGrade` legt die Stimmung des Wetters (`Mood` in `SkyWeather`) über das Volume-Profil. Die gemeinsamen Grundwerte stehen nur in `WeatherGrade`.
- Sonnenstrahlen: Der Dunst in `AtmospherePass` fragt je Abschnitt, ob die Sonne dort hinkommt (Karte der Wolkenschatten, Schattenkarte der Sonne). Die Kartengröße 512 steht in `Atmosphere.hlsl` und `AtmosphereFeature`. Die Wolkenschatten am Boden kommen weiter aus dem Light Cookie und passen nicht genau zu den Strahlen. In den letzten 300 m unter den Wolken blenden die Strahlen aus, darüber laufen ihre Durchgänge nicht (`SkyWeather.BeamCeiling`).
- Spiegelung im Wasser: `WaterMirror` zeichnet die Welt kurz vor dem Spielbild ein zweites Mal, von unterhalb der Wasserfläche (`SingleCameraRequest`). Regeln stehen in `MirrorRules`. Die Kamera ist vom Typ `Reflection`, damit URP `render scale` und STP weglässt. Sie nutzt `PC_MirrorRenderer.asset`, das der Szenenbau einmal aus `PC_Renderer.asset` kopiert: Nach Änderungen dort die Kopie löschen und neu bauen.
- Auf der Ebene `TransparentFX` (`WaterMirror.UnmirroredLayer`) liegt alles, was nicht ins Spiegelbild soll: Autos, kleine Partikel, Kaimauern unter Wasser. Eine schräge Schnittebene an der Wasserfläche gibt es nicht: Sie machte die Tiefe ungenau und der Dunst fiel aus. Böden und Wasser zeigen nach unten keine Seite und verschwinden von selbst.
- Neues Wasser braucht einen Kasten in `PrototypeSceneBuilder.WaterBoxes`, sonst bleibt die Spiegelung dort aus.
- Fassaden: `City.shader` kennt über `_ClearCoatMask` die Stockwerke je Texturhöhe (`StructureMeshFactory.StoreysPerTile`). Ist ein Stockwerk kleiner als 4,5 Pixel des fertigen Bildes, weichen Fenster, Relief und Glanz ihrem Durchschnitt. `_ClearCoatSmoothness` = 1 heißt getöntes Glas. Beide Namen sind von URP Lit geliehen, damit der SRP Batcher weiter greift.
- Dunkle Straßenschluchten: `CityShade` misst beim Bau der Stadt je Eckpunkt, wie hoch und wie nah die Dächer ringsum sind. `StreetShade` packt das in die Eckpunktfarbe (R Dachhöhe, G Abstand, B Ton, A Wärme des Hauses), der Shader rechnet daraus den freien Himmel. Weiß heißt „nichts ringsum“.
- Straße, Landebahn, Gehweg, Beton, Blech und Lack malt `SurfacePainter.Streets.cs`, immer mit Relief und Glanz-Maske.
- Bäume, Autos und Dachaufbauten der Städte verschwinden bei `DetailShare` (`PrototypeSceneBuilder`).
- Werte aus `[SerializeField]` stehen in Prefab und Szene. Neue Standardwerte im Code wirken erst nach einem Build.
- Beim Start von Play lädt Unity den Code nicht neu. Statische Felder müssen deshalb mit `RuntimeInitializeOnLoadMethod` zurückgesetzt werden.
- Meshes mit mehr als 65.535 Punkten brauchen `IndexFormat.UInt32`.
- Tonquellen, die bewegt werden, dürfen nicht am Jet hängen, sonst versetzt der Sound den Jet.
- Explosionen legen während des Spiels keine Objekte an. Mehr Partikel heißt: Obergrenze in `FxLayerSpec` prüfen.
- Bäume speichern ihre Höhe in der Länge der Normalen. `Foliage.hlsl` findet damit den Fuß des Baums wieder. Wer in `StructureMeshFactory.Tree` die Proportionen ändert, muss sie dort auch ändern.
- Werte von Shadern überleben das Ende von Play. `Devastation.Release` setzt die Schadenskarte deshalb zurück.
- `Graphics.RenderMeshInstanced` merkt sich jeden Aufruf bis zum Ende des Bildes. `RubbleFlight.Draw` läuft deshalb einmal pro Bild, nie pro Rechenschritt. Außerhalb von Play endet kein Bild: Werkzeuge nehmen `ExplosionDirector.FreezeRubble`.
- Farben und Stärken von Feuerball und Druckwelle stehen im Material. Neue Werte gehören nach `ExplosionSetup`, Standardwerte im Shader wirken dort nicht.
- `_Cutoff` hat in `City.shader` eine eigene Bedeutung: 0 heißt, das Material wird von der Atombombe nicht zusammengedrückt (Trümmer).
- Die Raketen und die Bombe am Jet sind eigene Objekte. Ihre Plätze stehen in `JetMissiles.RailPositions` und `JetBomb.RackPosition`.
- Flammen brauchen eine dunkle Partikelfarbe. Mit Weiß beleuchtet die Sonne sie wie weißen Rauch.
- Die Farbtextur (`Opaque Texture`) enthält Landschaft und Wolken, aber keinen Rauch. Verzerrung liegt deshalb unter dem Rauch.
- STP (Hochskalieren) und MSAA schließen sich aus. Mit MSAA schaltet URP STP ab und schreibt nur eine Warnung ins Log.
- `FrameTiming.gpuFrameTime` ist manchmal 0 oder unsinnig groß. Solche Werte vor dem Mitteln aussortieren.
- Das Bildschirmfoto-Modul von Unity ist nicht installiert. Bilder im Spiel gehen über `ReadPixels`.
- Es gibt keinen Audio Mixer: Unity bietet keine offene Schnittstelle, um ihn per Code anzulegen.
- `MasterOutput.OnAudioFilterRead` läuft auf dem Audio-Thread: keine Unity-Aufrufe, keine neuen Objekte.
- Doppler und Entfernung rechnet unser Code (`Doppler`, `SoundMix`), nicht Unity.

## Regeln
- Ein Skript, eine Aufgabe. Unter 300 Zeilen ist ein Richtwert.
- Regeln (Schaden, Lenkung, Flug) von Darstellung trennen, dann sind sie testbar.
- Verbindungen im Inspector setzen. Keine neuen `Instance`-Zugriffe.
- Schnittstellen erst, wenn es zwei echte Fälle gibt.
- Häufige Objekte wiederverwenden, in `Update` nichts suchen.
- Vor und nach einer Optimierung messen.

## Tests
**JetWars → Run Tests** oder *Window → General → Test Runner*. Das Ergebnis steht in der Console. Jeder behobene Regelfehler bekommt einen Test.

## Technische Schulden
| Was | Folge | Abbau |
|---|---|---|
| Waffen, HUD und Radar kennen nur `PracticeTarget` | keine anderen Ziele möglich | M1 |
| `FlightHud`: ein großes Skript mit `OnGUI` | schwer zu ändern, erzeugt Speichermüll | M3 |
| `PrototypeSceneBuilder` mit über 2000 Zeilen | unübersichtlich | M3 |
| Rund 50 `Instance`-Zugriffe auf Ton und Effekte | enge Kopplung | M3 |
| `CityMeshes.asset` (69 MB) liegt in Git | jede Änderung vergrößert das Repo um etwa 30 MB | nur bei echten Änderungen committen; vor einem Online-Repo Git LFS einrichten oder die Datei ausschließen |
| Drohnen fliegen mit eigener, einfacher Bewegung | andere Regeln als der Spieler | M2 prüfen |

## Shader: keine ungültigen Farben
Ein einziger NaN-Pixel wird durch Bloom zu einem großen weißen Fleck mit schwarzem Kern. Deshalb:
- Vor `pow`, `sqrt` und `log` den Wert mit `saturate` oder `max` begrenzen, auch wenn er an den Eckpunkten stimmt: Mit MSAA wird am Dreiecksrand darüber hinaus gerechnet.
- Nie durch etwas teilen, das 0 werden kann. Für interpolierte Normalen `SafeNormalize` nehmen.
- `PictureCheck` prüft das nach jedem Szenenbau, auch mit Explosionen und der Kamera im Feuer. `Stop NaNs` an der Kamera bleibt aus: Es kostet Leistung und würde neue Fehler verstecken. Als Netz begrenzt Bloom die Helligkeit auf 200.
