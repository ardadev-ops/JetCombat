# Forschungsbericht: Bild, Ton, Atmosphäre

Stand 1. Januar 2027. Er ergänzt `RESEARCH.md` und wurde **vor** dem Code der zugehörigen Etappen geschrieben.
„Gelesen“ heißt: Seite geöffnet. „Suche“ heißt: nur aus einem Suchergebnis bekannt, also schwächer belegt.

## 1. Bewertung

| Bereich | Ist-Zustand | Größte Schwäche |
|---|---|---|
| Jet | eigenes Modell, ca. 32.000 Dreiecke, PBR, Lichter | per Code modelliert, kein gescanntes oder handgebautes Modell |
| Himmel | räumliche Wolken, Dunst, vier Wetterlagen | neue Fassung noch nicht auf Bildern geprüft |
| Gelände | Hügel, Felder, Wälder, drei Städte | aus der Nähe glatt: eine gestreckte Textur pro Hang |
| Effekte | mehrstufige Explosion, Spuren, Kondensation | kein Rauch am beschädigten Jet |
| **Ton** | **alles per Code erzeugt, 22 kHz** | **ein einziger Triebwerksklang, nur in der Tonhöhe verschoben; kein Doppler, keine Gegner zu hören** |
| Technik | URP 17, 110–137 FPS im Editor | `JetAudio` macht auf 513 Zeilen alles allein |

## 2. Ton

**Triebwerk**
- *Profis:* mehrere Aufnahmen bei festen Drehzahlen, dazwischen Überblendung. Microsoft Flight Simulator blendet Aufnahmen nach Drehzahl und warnt vor zu starker Tonhöhenverschiebung (ca. 300 Cent). [MSFS-Doku](https://docs.flightsimulator.com/msfs2024/html/4_Sound/Aircraft_Audio/Engine_Audio_Setup.htm) (Suche)
- *Auch wichtig:* lange Schleifen, weil Piloten die Drehzahl oft halten; getrennte Ebenen für Triebwerk, Luftstrom und Klappern. [Interview zum Flight Simulator](https://www.asoundeffect.com/flight-simulator-2020-sound/) (gelesen)
- *Typischer Fehler:* ein Klang, der nur höher und tiefer wird. Genau das hatten wir.
- *Entscheidung:* drei Ebenen (Leerlauf, Reise, Volllast) plus Nachbrenner, gesteuert von einer trägen Drehzahl. Verschiebung höchstens ±3 Halbtöne.

**Nachbrenner**
- Das „Knistern“ entsteht durch stoßartige, sehr steile Druckanstiege, nicht bloß durch Lautstärke. [Gee u. a., AIAA 2013-2190](https://physics.byu.edu/docs/publication/2120) (gelesen, Anfang)
- *Folge:* Echte Aufnahmen schlagen gefiltertes Rauschen.

**Doppler**
- Der Flight Simulator nutzt die echte Formel (gleiches Interview, gelesen).
- Unity leitet das Tempo aus der Positionsänderung ab. Ein Neustart des Jets erzeugt dabei einen Sprung. [Erklärung](https://bugnet.io/blog/fix-unity-audio-source-doppler-pitch-too-extreme) (Suche, Firmenblog)
- *Entscheidung:* Formel selbst rechnen, mit den Geschwindigkeiten aus dem Spiel. Das ist testbar und springt nicht.

**Mischung und Werkzeuge**
- Eigene Audiofilter laufen auf dem Mixer-Thread; wird der zu spät fertig, knackst es. Unity empfiehlt eingebaute Effekte. [Unity-Doku](https://docs.unity.com/en-us/engine/6000.7/manual/audio/optimization/audio-threads/custom-filters.md) (gelesen)
- **FMOD/Wwise: jetzt nein.** FMOD wäre für kleine Projekte kostenlos ([Lizenz](https://fmod.com/licensing), Suche), lohnt sich aber erst mit Tondesigner und vielen Klängen.
- **AudioMixer: später.** Er lässt sich nicht sauber per Szenen-Builder erzeugen. Ducking und Gruppenlautstärke liegen vorerst in einer kleinen Klasse.

## 3. Bild

**Wolken**
- Ace Combat 7 nutzt trueSKY statt selbst gebauter Voxelwolken: kombinierte 3D-Rauschmuster, Mie-Streuung für die Stimmung. Anfangs fraßen Wolken rund 60 % der GPU, später 30–40 %. [GameBusiness.jp](https://www.gamebusiness.jp/article/2019/11/06/16410.html) (gelesen)
- Unser Ansatz folgt demselben Prinzip wie [Nubis](https://advances.realtimerendering.com/s2022/SIGGRAPH2022-Advances-NubisEvolved-NoVideos.pdf) (Suche) und rechnet in halber Auflösung.
- *Ideen für später:* Ton wird in Wolken dumpfer, Infrarotraketen verlieren dort ihr Ziel (gleiche GameBusiness-Quelle).

**Gelände**
- Sichtbare Wiederholung bricht man mit zufällig versetzten Texturproben, steile Hänge brauchen Projektion von drei Seiten. [Unity-Blog](https://blog.unity.com/de/technology/procedural-stochastic-texturing-in-unity), [Shader-Graph-Beispiele](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.3/manual/Shader-Graph-Sample-Terrain-Solutions.html) (Suche)
- *Entscheidung:* eigener Geländeshader, der Gras, Erde und Fels nach Steigung mischt.

**Pipeline:** bei URP bleiben. HDRP würde alle Shader ungültig machen. VFX Graph ist nicht nötig, das Partikelsystem reicht bei unseren Mengen.

## 4. Was Code nicht lösen kann

| Bedarf | Warum | Kostenloser Weg |
|---|---|---|
| Jet-Modell | größter Abstand zu Ace Combat | Modell mit passender Lizenz in `Assets` legen |
| Fototexturen (Fels, Gras, Asphalt) | erzeugte Muster wirken künstlich | CC0-Bibliotheken |
| Funkstimmen | Sprecher fehlen, deshalb noch kein Funk | selbst aufnehmen |
| Triebwerk in Originalqualität | wir nutzen Vorschau-Dateien | Freesound-Konto, siehe `Assets/Audio/CREDITS.md` |

## 5. Reihenfolge

1. Ton: Triebwerk, Luftstrom, Kanone, Explosionen, Vorbeiflüge, Warnung
2. Gelände aus der Nähe
3. Rauch am beschädigten Jet
4. Prüfung im Spiel, danach Feinschliff

**Budget:** 60 FPS, also 16,7 ms pro Bild. Höchstens 32 hörbare Stimmen (Projekteinstellung).

## 6. Lücken der Recherche

- **Reddit:** keine brauchbaren Treffer, daher nichts zitiert.
- **Gesperrt:** Unreal-Interview zu Ace Combat 7 und die Seite der Penn State University.
- **Nicht gefunden:** Vorträge zum Ton von Ace Combat 7 oder Project Wingman.
- **MSFS-Doku:** Text ließ sich nicht laden, die Zahlen stammen aus Suchergebnissen.
- **Referenzbilder:** sind nie angekommen, deshalb kein direkter Vergleich.
