# Grafik-Umbau

Ziel: moderner Militärflug-Look, lesbar im Kampf, 200 FPS bei 2560 × 1440 (RTX 4050 Laptop). Pipeline: URP 17.7, Forward+, HDR.

## Bestandsaufnahme (Bilder vor v0.18)

| Schwäche | Wirkung | Etappe |
|---|---|---|
| Himmel ohne Tiefe, Wolken als Sprites, milchiger Dunst | sehr groß | 1 |
| Jet und Drohnen aus einfachen Körpern, orange Streifen | sehr groß | 2 |
| Wasser dunkel und flach | mittel | 1 |
| Flammen, Rauch, Explosionen ohne Licht und Struktur | groß | 2 |
| Gelände, Dächer und Straßen aus der Nähe einfach | groß | 3 |

## Etappe 1: Himmel, Wolken, Licht, Wasser

| Was | Dateien | Warum | Kosten |
|---|---|---|---|
| Himmel, Dunst und räumliche Wolken aus gemeinsamen Farben | `Atmosphere.hlsl`, `Sky.shader`, `AtmospherePass.shader`, `AtmosphereFeature.cs` | Ferne Berge werden blau, Wolken geben Höhe und Größe | Wolken in halber Auflösung; größter neuer GPU-Posten |
| Vier Wetterlagen, `F3` | `SkyWeather.cs` | Abwechslung; Sonne, Umgebungslicht und Spiegelung passen zusammen | nur beim Wechsel |
| Rauschtexturen | `CloudNoiseFactory.cs` | Formen der Wolken, werden beim Bauen erzeugt | ca. 1,3 MB |
| Wasser mit Spiegelung und Glitzern | `Water.shader` | Flüsse wirkten wie schwarze Flächen | gering |
| ACES-Filmkurve, HDR-Farbkorrektur, Bloom ab 1,6 | `PrototypeSceneBuilder.cs` | helle Wolken behalten Zeichnung, nur Feuer und Sonne strahlen | gering |

## Etappe 2: Jet, Drohnen, Effekte

| Was | Dateien | Warum | Kosten |
|---|---|---|---|
| Neues Jetmodell: Klappenspalte, Düsen, Außenlasten, Cockpit mit Pilot, Glaskanzel | `JetMeshFactory.cs` | Material ersetzt keine fehlende Form | 32.000 Dreiecke |
| Lackierung 2048 px, Kennung | `SurfacePainter.cs` | Platten und Nieten bleiben nah scharf | ca. 15 MB Texturspeicher |
| Neue Drohne | `JetMeshFactory.cs` | bestand aus Kugeln und Quadern | 6.400 Dreiecke je Drohne |
| Nachbrenner mit Stoßdiamanten, Hitzeflimmern | `Exhaust.shader`, `HeatHaze.shader`, `JetVisual.cs` | Schub wird sichtbar | klein, nur hinter dem Jet |
| Kondensation ab 4,5 g, Kondensstreifen ab 1.900 m, Positionslichter | `JetSpeedFx.cs`, `JetNavLights.cs` | Rückmeldung zu G und Höhe | gering |
| Druckwelle, Trümmer, beleuchteter Rauch | heute `Combat/Explosions/`, `FxPuff.shader` | Treffer wirken stärker | Überzeichnung, im Kampf messen |
| Jet zieht beim Beschleunigen leicht voraus | `ChaseCamera.cs` | Schub spürbar; Zielen und Zoom unverändert | keine |

## Krater, Trümmer, Wellen (1. Januar 2027)

Was aus welcher Bibliothek kommt, steht in `BIBLIOTHEKEN.md`. **Im Spiel noch nicht geprüft, FPS noch nicht gemessen.**

| Was | Dateien | Kosten |
|---|---|---|
| Echte Mulden im Boden | `Craters.cs`, `CraterShape.cs`, `Damage.hlsl` | höchstens 32, je rund 3.200 Dreiecke, Berechnung nebenher |
| Rollende Brocken mit Textur | `RubbleFlight.cs`, `CraterDebris.cs`, `RubbleTextures.cs` | höchstens 128 in der Luft |
| Wirbel in Rauch und Feuer | `SmokeSwirl.cs` | gering |
| Wellen mit Schaum | `OceanSurface.cs`, `Water.shader` | eine Textur 128 × 128, Berechnung nebenher |
| Boden ohne Kachelmuster | `Terrain.shader` | mehr Texturzugriffe in der Nähe |

## Bewusst nicht eingeschaltet

- **Tiefenunschärfe:** verwischt Ziele. Bewegungsunschärfe gibt es seit Etappe 4, schwach und abschaltbar.
- **Screen Space Reflections:** teuer; im Flug spiegelt fast nur Himmel, das übernimmt eine Reflection Probe.

## Stand

Shader gegen die URP-Dateien übersetzt, C# kompiliert, Modelle und Himmel in einer Vorschau geprüft.
**Im Spiel noch nicht geprüft, FPS noch nicht gemessen.**

## Etappe 3 (offen)

Gelände aus der Nähe, Fels und Wald, Dächer, Straßen und Anlagen, Qualitätsstufen nach Messung.

## Etappe 3: Ton und Gelände (1. Januar 2027)

Grundlage: `RESEARCH_AAA.md`. **Stand: kompiliert und getestet, im Spiel noch nicht geprüft.**

| Was | Dateien | Warum | Kosten |
|---|---|---|---|
| Ton in Module geteilt, echte Aufnahmen | `Scripts/Audio/*`, `Assets/Audio` | ein Triebwerksklang wurde nur höher und tiefer | höchstens 30 Tonquellen, 12 MB |
| Geländeshader mit Luftbildern | `Shaders/Terrain.shader`, `Textures/Terrain` | Hänge waren aus der Nähe glatt | mehr Texturzugriffe, noch nicht gemessen; 21 MB |
| Rauch am beschädigten Jet | `Scripts/Combat/JetDamageFx.cs` | Schaden war nur im HUD sichtbar | höchstens 300 Partikel |

**Messwerte Ton** (nachgerechnete Mischung, nicht angehört): Triebwerk 3 dB lauter als in v0.19 im gut hörbaren Bereich,
Kanone 1 dB lauter, 0,004 % übersteuerte Abtastwerte im lautesten Moment, keine Sprünge an den Schleifen.

**Offen:** Funkstimmen (Sprecher fehlen), dumpfer Ton in Wolken, Anlassen und Abstellen des Triebwerks, Dächer und
Straßen aus der Nähe, Belichtungsanpassung, Qualitätsstufen.

## Etappe 4: Licht, Luft, Lack (1. Januar 2027)

Grundlage: Abschnitt „Realistischere Grafik“ in `RESEARCH.md`. **Stand: in Unity auf Standbildern geprüft, einmal
nachgebessert (Dunst zu dicht, Wasser zu dunkel). Die Nachbesserung ist noch nicht gesehen, FPS sind nicht gemessen.**

| Was | Dateien | Warum | Kosten |
|---|---|---|---|
| AgX statt ACES, Kontrast 1,5 | `PrototypeSceneBuilder.cs` | weniger harter Kontrast, helle Farben laufen nach Weiß aus | keine erwartet |
| Dunst in zwei Schichten: Luft (8 km, blau) und Bodendunst | `Atmosphere.hlsl`, `SkyWeather.cs` | Ferne war aus großer Höhe zu klar | einige Rechenschritte je Pixel |
| Drei Wolkenstufen, `F4` | `CloudQuality.cs`, `AtmosphereFeature.cs` | größter GPU-Posten wird einstellbar | siehe Messung |
| Lack mit Ruß, Schlieren, blanken Kanten, hellem Bauch | `JetPaint.shader` | Textur wiederholt sich und kennt keine Düse | nur Pixel des Jets |
| Helleres Wasser mit kräftigeren Wellen | `Water.shader` | Flüsse wirkten wie schwarze Flächen | keine |
| Feuchte Ufer | `Terrain.shader` | harte Kante zwischen Wiese und Wasser | sehr gering |
| Bewegungsunschärfe, `F5`, pausiert beim Zielen | `GraphicsOptions.cs`, `MotionBlurRule.cs` | Tempo spürbar, Ziele bleiben scharf | siehe Messung |

### Messen
**JetWars → Measure Graphics** startet Play, misst vier Ansichten in neun Varianten bei `render scale` 1,00 und fliegt
einmal durch die Wolken. Ergebnis: `Logs/DesignShots/benchmark/messung.csv` und ein Bild je Variante. Verglichen werden auch
die drei Wolkenwege (räumlich, Billboards, Mischung).

Im Editor sind die Zahlen verzerrt. Vergleichbar ist der Test-Player: `BenchmarkPlayerBuilder.Build` (nur in einer Kopie des
Projekts starten, ändert PlayerSettings), dann `JetWarsBench.x86_64 -force-vulkan -jw-bench -jw-rt-width 2560 -jw-rt-height 1440`.
`-jw-views 1` misst nur die Stadt und dauert knapp eine Minute.

**Gemessen am 1. Januar 2027**, RTX 4050 Laptop, 2560 × 1440, Linux, Vulkan, Stadtansicht:

| Variante | Bild ms | FPS |
|---|---|---|
| vorher: volle Auflösung, 4× MSAA | 8,7 | 115 |
| ohne MSAA | 7,3 | 136 |
| ohne Schatten | 7,1 | 141 |
| ohne Wolken | 7,2 | 138 |
| ohne SSAO | 8,0 | 126 |
| STP, 70 % Auflösung | 5,9 | 170 |
| **STP, 60 % Auflösung (Start im Spiel)** | **5,1** | **195** |
| STP, 50 % Auflösung | 4,5 | 224 |
| echter Flug mit Regler (drei Läufe) | 4,9 | 203–205 |

**Nach Schritt 2 (Schatten bis 7000 m, Farbstimmung je Wetter), je zwei Läufe:** STP 60 % vorher 202 und 198 FPS, jetzt 189; Grafikkarte
4,9 → 5,2 ms. Echter Flug mit Regler 204 → 202–205 FPS.

**Nach Schritt 3 (Sonnenstrahlen), 2560 × 1440:** Die Strahlen kosten 0,1 bis 0,4 ms auf der Grafikkarte, bei „Klar“ und „Sturm“ (STP 60 %, mit und
ohne Strahlen im selben Lauf). Stadt „Klar“ 179–180 FPS, ohne Strahlen 180–187. Echter Flug mit Regler 193–196 FPS (Auflösung 55–60 %), der Stand
davor in derselben Sitzung 200–224. Die Läufe schwanken stark, das Ziel von 200 FPS ist damit knapp verfehlt.

**Nach Schritt 4 (Spiegelung im Wasser), Ansicht `wasser`, STP 60 %, mit und ohne im selben Lauf:**

| Auflösung | ohne | Spiegelkamera | Unitys Screen Space Reflection (nur Test) |
|---|---|---|---|
| 1920 × 1080 | 3,8–3,9 ms, 252 FPS | 4,4–4,5 ms, 208–221 FPS | 3,9–4,0 ms, 241–245 FPS |
| 2560 × 1440 | 5,1–5,2 ms, 190 FPS | 5,8–5,9 ms, 166–171 FPS | 5,4 ms, 184 FPS |

Zeiten der Grafikkarte. Die Spiegelkamera kostet 0,6 bis 0,8 ms, aber nur mit Wasser im Bild und unter 400 m Höhe. Darüber
sah man in der Ansicht `stadt` kaum einen Unterschied, sie kostete dort aber 0,7 ms. Echter Flug mit Regler bei
1440p: 182–204 FPS mit `render scale` 0,45–0,60 (Messungen schwankten an dem Tag stark).

**Nach Schritt 5 (Stadt und Oberflächen), 1920 × 1080, Ansicht `stadt`, Bildzeit:** volle Auflösung 6,3 → 6,9 ms (158 → 144 FPS), STP 60 % 4,1 → 4,4 ms
(243 → 225 FPS). Davon kostet die größere Sichtweite der Bäume und Autos höchstens 0,2 ms. Echter Flug mit Regler 289 → 283 FPS (`render scale` 0,75 → 0,65).
2560 × 1440, je zwei Läufe: volle Auflösung 9,1–9,3 → 9,9–10,3 ms, STP 60 % 5,6–5,7 → 5,9–6,0 ms (177 → 166–171 FPS). Echter Flug mit Regler 190–197 → 193–196 FPS
(`render scale` 0,55–0,60 in beiden Ständen).

Ein Umbau des Wolkenfilters auf reduzierte Auflösung brachte nichts Messbares und wurde verworfen.

### Auflösung und Regler
- **STP** (Spatial-Temporal Post-Processing, in Unity enthalten) setzt das Bild aus mehreren kleineren zusammen. Es glättet auch
  Kanten, läuft nur ohne MSAA und steht in `PC_RPAsset`. Der Szenenbau setzt es.
- **Regler:** `PerformanceGuard` misst die Arbeit der Grafikkarte, `QualityLadder` entscheidet: erst Auflösung (45–75 %), dann
  Bewegungsunschärfe, SSAO, Wolken, zuletzt Schatten. Ist der Prozessor oder VSync die Bremse, bleibt das Bild, wie es ist.
  Im Editor ist der Regler aus (fest 60 %): Dort bremsen die Fenster des Editors, ein schlechteres Bild hilft nicht.
- **Offen:** Geisterbilder hinter Jet, Drohnen und Rauch im Spiel prüfen. 1 % low liegt bei rund 90 FPS. Explosionen sind nicht
  neu gemessen.

### Feintuning im Inspector
- `SkyWeather`: `Air Scattering` (blaue Ferne), je Wetter `Visibility`, `Haze Height`, `Coverage`
- `GraphicsOptions`: `Cloud Quality`, `Motion Blur`, `Blur Intensity`
- Material `M_JetBody`: `Soot`, `Streaks`, `Wear`
- `SkyWeather`: `Sunlight`, `Shadow Light` (Licht im Schatten), je Wetter `Mood` (Farbstimmung)
- `WaterMirror`: `Resolution` (0,4 der Bildgröße), `Detail` (wie früh kleine Dinge wegfallen); an/aus mit `F6`
- `SkyWeather`, je Wetter `Beams`: Stärke der Sonnenstrahlen, 0 = aus
- `PC_RPAsset`: Schatten bis 7000 m, Stufen bei 32, 240 und 960 m
- Volume-Profil `SampleSceneProfile`: Tonemapping `Contrast`. Der nächste Szenenbau setzt diese Werte zurück. Color Adjustments überschreibt das Wetter.
