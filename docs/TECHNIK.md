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
- **Combat:** `JetGun`, `JetMissiles` (Aufschaltung, Start, Effekte), `MissileGuidance` (Lenkregeln), `Ballistics` (Flugbahn der Kugeln), `JetHealth`, `PracticeTarget`, `DroneBrain`, `EnemyFire`, `FallingWrecks`, `CombatFx` (Mündungsfeuer, Einschläge).
- **Combat/Explosions:** `ExplosionDirector` ist der einzige Eingang und meldet jede Explosion über `Exploded`. Ton und Kamera hören nur darauf. `ExplosionProfile` enthält die Zahlen, `ExplosionFx` macht daraus Partikel, `FxLayers` besitzt die Partikelsysteme. `FireVolumes` zeichnet die Feuerbälle als Raymarching in Würfeln (höchstens 48), `SmokeTowers`, `BlastLights`, `GroundFires` und `BurnMarks` haben feste Plätze. `BlastWaves` schiebt Rauch im Shader zur Seite. Regeln ohne Darstellung: `BlastRules`, `FireRules`, `ExplosionVariant`, `FlashLimiter`, `KillSequence`, `BurnSlots`.
- **Schadenskarte:** `DamageMap` merkt sich Ort, Radius und Stärke (ohne Unity-Darstellung, getestet). `Devastation` gibt sie als Liste plus Raster an die Shader, `Damage.hlsl` liest sie. Heile Gegenden kosten einen Zugriff. Boden (`Terrain.shader`), Häuser und Straßen (`City.shader`) und Bäume (`Foliage.shader`) nutzen dieselbe Karte. `FireShine` verteilt den Feuerschein, `CraterDebris` die Brocken.
- **Krater und Trümmer:** `Craters` rechnet das Netz einer Mulde nebenher auf einem zweiten Thread, die Shader schneiden dort Boden und Straße aus. `RubbleFlight` rechnet die fliegenden Brocken, `SmokeSwirl` die Wirbel im Rauch.
- **Wege der Drohnen:** `FlightRoutes` tastet die Stadt auf 230 m Höhe ab, verteilt auf viele Bilder. `RouteFollower` führt eine Drohne den Weg entlang.
- **World:** Verkehr, Wetter, Luftverkehr, `PerformanceGuard`.
- **Cameras, UI:** Darstellung.
- **Audio:** `AudioBank` enthält alle Dateien, `SoundMix` die Lautstärken der Gruppen, `VoicePool` die Tonquellen für Einzelgeräusche. `MasterOutput` sitzt am Hörer und begrenzt die Summe. Regeln ohne Darstellung: `EchoRules`, `BlastDuck`, `PeakLimiter`, `MixRules`, dazu `BlastRules` für Explosionen (`Reach`: große Feuer klingen weiter weg noch nah).
- **Editor:** erzeugt Welt, Materialien, Prefabs und Szene aus Code.

## Wichtig zu wissen
- Die Szene entsteht durch **JetWars → Build Flight Prototype Scene**. Änderungen von Hand in der Szene gehen beim nächsten Build verloren.
- Werte aus `[SerializeField]` stehen in Prefab und Szene. Neue Standardwerte im Code wirken erst nach einem Build.
- Beim Start von Play lädt Unity den Code nicht neu. Statische Felder müssen deshalb mit `RuntimeInitializeOnLoadMethod` zurückgesetzt werden.
- Meshes mit mehr als 65.535 Punkten brauchen `IndexFormat.UInt32`.
- Tonquellen, die bewegt werden, dürfen nicht am Jet hängen, sonst versetzt der Sound den Jet.
- Explosionen legen während des Spiels keine Objekte an. Mehr Partikel heißt: Obergrenze in `FxLayerSpec` prüfen.
- Bäume speichern ihre Höhe in der Länge der Normalen. `Foliage.hlsl` findet damit den Fuß des Baums wieder. Wer in `StructureMeshFactory.Tree` die Proportionen ändert, muss sie dort auch ändern.
- Werte von Shadern überleben das Ende von Play. `Devastation.Release` setzt die Schadenskarte deshalb zurück.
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
- `PictureCheck` prüft das nach jedem Szenenbau. `Stop NaNs` an der Kamera bleibt aus: Es kostet Leistung und würde neue Fehler verstecken. Als Netz begrenzt Bloom die Helligkeit auf 200.
