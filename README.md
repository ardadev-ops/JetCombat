# JetWars

Ein 3D-Kampfjet-Spiel mit riesiger persistenter Welt, zwei Fraktionen, eroberbaren
Hangars, Missionen, Koop + PvP und frei designbaren Jets. Setting: reale moderne Jets.
Engine: **Unity 6000.7 LTS** (URP, Input System), Sprache: **C#**.

Aktueller Stand: **Flugprototyp (v0.19)**. Man fliegt frei über drei Großstädte und eine
Berglandschaft und kämpft mit Kanone und Lenkraketen gegen Drohnen. Eine Mission mit Ziel
und Ende kommt als Nächstes.

Mehr dazu: [Spieldesign](docs/GDD.md) · [Technik](docs/TECHNIK.md) ·
[Roadmap](docs/ROADMAP.md) · [Recherche](docs/RESEARCH.md)

## Starten

1. Unity Hub öffnen → **Add / Add project from disk** → diesen Ordner auswählen.
   (Installierte Editor-Version: `6000.7.1f1`, Linux-Editor mit Windows-Build-Support.)
2. Projekt öffnen, warten bis der erste Import fertig ist.
3. Szene `Assets/Scenes/FlightPrototype.unity` öffnen (wird normalerweise automatisch geladen).
4. **Play** drücken. Die Maus wird gefangen – mit `Esc` gibt man sie im Editor wieder frei,
   ein Linksklick holt sie zurück ins Spiel.

Die Szene wird per Menü **JetWars → Build Flight Prototype Scene** komplett aus Code neu
erzeugt (Materialien, Platzhalter-Jet-Prefab, Welt). Alles Generierte kann jederzeit
gefahrlos gelöscht und neu gebaut werden. Für Vorher/Nachher-Vergleiche rendert
**JetWars → Capture Design Screenshots** die Szene aus festen Blickwinkeln (ohne HUD). Nach jedem Szenenbau geschieht das
automatisch. **JetWars → Measure Graphics** misst, was die einzelnen Grafikeffekte kosten.

**JetWars → Check For Invalid Pixels** sucht bei vollem Nachbrenner in jedem Wetter nach ungültigen Farben (NaN, unendlich,
negativ), aus denen Bloom weiße Flecken macht. Auch das läuft nach jedem Szenenbau, das Ergebnis steht in der Console.

## Steuerung

Fliegen geht nur mit **WASD**, die Maus ist für Schießen und Zielen reserviert.

| Aktion | Maus + Tastatur | Gamepad |
|---|---|---|
| Nase runter / Sturz | `W` | Linker Stick hoch |
| Nase hoch / Steigen | `S` | Linker Stick runter |
| Links kurven | `A` halten | Linker Stick links |
| Rechts kurven | `D` halten | Linker Stick rechts |
| Rolle links (360°, Barrel Roll) | `Q` | D-Pad links |
| Rolle rechts (360°, Barrel Roll) | `E` | D-Pad rechts |
| Rolle abbrechen (manuell weitersteuern) | Gegenrichtung (`A`/`D`, `Q`/`E`) oder Roll-Taste erneut | D-Pad-Gegenrichtung / erneut |
| Roll-Modus: Bank-Assist / Manuell | `C` | `LB` |
| Feuer (Bordkanone) | Linke Maustaste | `RT` |
| Rakete (Ziel im Blick halten, bis die Raute rot ist) | `Leertaste` / `F` / mittlere Maustaste | `A` |
| Atombombe (fällt auf den Ring im Bild) | `B` | `Y` |
| Zielen (Zoom + enges Fadenkreuz) | Rechte Maustaste | `LT` |
| Nachbrenner | `Shift` | `RB` |
| Luftbremse (halten) | `X` | `B` |
| Reset (Spawn) | `R` | Start |
| Pitch umkehren (`W` = Nase hoch) | `I` | – |
| Hilfe ein/aus | `F1` | – |
| Wetter wechseln (klar, Abendrot, bedeckt, Sturm) | `F3` | – |
| Wolkenqualität (niedrig, mittel, hoch) | `F4` | – |
| Bewegungsunschärfe an/aus | `F5` | – |
| Spiegelung im Wasser an/aus | `F6` | – |
| Bildschirmfoto nach `Logs/DesignShots` | `F12` | – |

- **Schub ist automatisch**: Der Schub läuft von allein auf 100 %, `Shift` schaltet den
  Nachbrenner dazu.
- **A/D kurvt, nicht nur rollt**: Der Jet legt sich in die Kurve (bis 68° Schräglage) und
  dreht sich von selbst in die Richtung; lässt du `A`/`D` los, richtet er sich wieder gerade.
  Mit `S` ziehst du die Kurve enger.
- **Tempo und Kurve**: Bei 864 km/h dreht der Jet am besten, das HUD markiert die Stelle mit
  `KURVE`. Darüber werden die Kurven weiter, darunter dreht er schlechter. Harte Kurven kosten
  Fahrt, ein Sturzflug bringt sie zurück.
- **Strömungsabriss**: Erst rüttelt der Jet und das HUD zeigt `ZU LANGSAM`, dann sinkt die Nase.
  `S` und Bremse loslassen genügt, er fängt sich selbst.
- **Rolle / Barrel Roll**: `Q` (links) oder `E` (rechts) drücken
  rollt den Jet einmal komplett um die Längsachse (360° in ca. 1,3 s) und fängt ihn exakt
  waagerecht wieder ab. Während der Rolle kurvt der Jet nicht mit; `S` oder `W` gedrückt
  halten macht daraus eine enge Fassrolle bzw. einen Looping mit Rolle.
- **Rolle unterbrechen (Skill)**: Die automatische Rolle lässt sich jederzeit abbrechen –
  mit der Gegenrichtung (`A`/`D` halten, `Q`/`E` drücken, D-Pad) oder indem man die
  Roll-Taste erneut drückt (z. B. `E` während des Rechtsrollens). Der Jet stoppt sofort
  auf dem erreichten Rollwinkel, die Rollgeschwindigkeit wird auf das manuelle Maß
  begrenzt und die normale Bank-Steuerung übernimmt: hältst du die Gegenrichtung, legt
  er sich direkt in die Gegenkurve; lässt du alles los, rollt er aus dem erreichten
  Winkel auf dem kürzesten Weg wieder waagerecht. Ein erneuter Roll-Befehl startet eine
  neue volle Rolle von der aktuellen Lage aus. Am Gamepad rollt das D-Pad links/rechts,
  Gegenrichtung oder erneutes Drücken bricht ab.
- **Roll-Modus / Spieler-Stil (`C` oder `LB`)**: Zwei Flugstile, jederzeit umschaltbar
  (HUD zeigt `MANUAL ROLL`):
  - **Bank-Assist (Standard)**: `A`/`D` steuern einen Ziel-Schräglagewinkel bis 60°;
    lässt du los, richtet sich der Jet automatisch waagerecht aus. Einsteigerfreundlich
    und für schnelle Kurven.
  - **Manuell**: `A`/`D` steuern direkt die Rollrate (bis `Max Roll Rate`, Standard
    130°/s); lässt du los, **bleibt** der aktuelle Rollwinkel erhalten. Du kannst also
    bewusst Messerflug (90°), Rückenflug (180°) oder beliebige Schräglagen halten und
    daraus kurven – der Bank-to-Turn-Effekt wirkt weiterhin über die tatsächliche
    Schräglage, bei Rückenflug also in die entgegengesetzte Richtung. Eine 360°-Rolle
    lässt sich auch hier per `Q`/`E` starten und jederzeit unterbrechen; der
    Modus-Wechsel bricht eine laufende Rolle sofort ab und übergibt die Kontrolle.
- **Luftbremse (`X` / Gamepad `B`) – Energie & Tempo als Skill**: Gedrückt halten bremst
  den Jet kräftig (`Airbrake Deceleration`, Standard 45 m/s² bei hoher Fahrt, nimmt
  Richtung Stallgeschwindigkeit ab), schaltet den Nachbrenner aus
  und macht das Flugzeug wendiger (Nick- und Bank-to-Turn-Rate ×1,3, Geschwindigkeitsvektor
  folgt schneller der Nase). Ideal, um hinter einem Gegner zu bleiben oder eine enge Kurve
  zu „eindrehen“ – danach wieder loslassen und mit Nachbrenner Fahrt aufnehmen.
- **G-Blackout (Tunnelblick)**: Oberhalb von `Blackout Start G` (Standard 6 g) baut sich bei
  anhaltendem Ziehen ein Schwarzwerden auf (dunkler Rand + engeres Sichtfeld, HUD-Warnung
  `G-BLACKOUT`). Bei 100 % verliert der Jet bis zu `Blackout Pitch Penalty` (25 %) Nick-
  autorität. Lässt man den Pull nach, erholt sich das Sichtfeld deutlich schneller als es
  aufbaut – gesteuertes Ziehen statt Dauerpull lohnt sich. Reine Rollen bleiben bei 1 g.
- **W = Nase runter** ist die klassische Joystick-/GTA-Belegung. Falls du lieber `W` für
  Nase hoch willst: `I` drücken (HUD zeigt dann `PITCH INVERTED`) oder `Invert Pitch` im
  Inspector anhaken. In `JetFlightModel`/`JetInputReader` ist die Zuordnung jederzeit änderbar.
- Der Gamepad-Rechte-Stick giert zusätzlich direkt (Feintuning, optional).

## Was der Prototyp kann

- **Flugmodell** (`Assets/Scripts/Flight/JetFlightModel.cs`): arcade-taugliches Flugmodell mit
  Schub, Luftwiderstand, Energieeffekt (Steigen kostet, Sturz bringt Geschwindigkeit),
  Stall-Sog bei zu wenig Fahrt, Bank-to-Turn und automatischem Geradeausrichten.
  Dazu kommt die **Rollen-Mechanik**: ein State-Machine-Manöver für volle 360°-Rollen mit
  Beschleunigungs- und Abfangphase, das immer exakt waagerecht endet und bei niedriger
  Fahrt schwächer ausfällt. Jede neue Roll-Anfrage oder Gegensteuerung bricht das Manöver
  sofort ab und gibt die manuelle Banksteuerung ab dem aktuellen Rollwinkel zurück.
  Zusätzlich gibt es zwei umschaltbare Steuerungsstile: **Bank-Assist** (Ziel-Schräglage,
  Auto-Level) und **Manuell-Roll** (direkte Rollrate, kein Auto-Level, beliebige
  Schräglage haltbar).
  Die Fluglage (Kurs, Nickwinkel, Schräglage) wird direkt aus dem Zustand berechnet statt
  über Physik-Drehmomente, dadurch bleiben Rollen, Kurven und Loops sauber getrennt und der
  Jet kann nicht ins Trudeln geraten.
  **G-Last & Energie:** Harte Kurven und enge Loops erzeugen eine G-Last (HUD-Leiste `G`,
  9 g bei vollem Zug ab 864 km/h, gemessen an der Flugbahn) und kosten zusätzlich Fahrt
  (induzierter Widerstand). Reine Rollen bleiben bei 1 g und kosten keine Energie;
  Nachbrenner gleicht den Verlust aus, macht die Kurve aber weiter. Die Regeln dazu stehen in
  `FlightEnvelope.cs`.
  **Luftbremse & G-Blackout:** `X`/`B` bremst aktiv und erhöht gleichzeitig die
  Kurvenleistung (wendiger Eindreh-Modus, Nachbrenner gesperrt). Anhaltend hohe G-Last
  baut einen Tunnelblick mit leichtem Autoritätsverlust auf, der sich nach dem Nachlassen
  wieder auflöst.
- **Eingabe** (`Assets/Scripts/Flight/JetInputReader.cs`): WASD, Maus für Feuer/Zielen,
  Nachbrenner, Luftbremse, Modus-Umschaltung; `Q`/`E` für die
  Rolle, D-Pad am Gamepad; alles auch per Gamepad.
- **Bordkanone** (`Assets/Scripts/Combat/JetGun.cs`): Platzhalter-Zwillingskanone mit
  60 Schuss/s im Wechsel aus zwei Mündungen, gepoolten Leuchtspur-Tracern mit HDR-Glühen
  und echten Einschlägen (jede Kugel wird pro Frame gegen die Welt gestrahlt).
  **Zielhilfe:** Die Kugeln fliegen nicht mehr stur geradeaus, sondern konvergieren auf den
  Punkt unter dem Fadenkreuz (700 m, bzw. die Weltoberfläche darunter). Kommt eine Drohne
  ins Visier (bis 7° Abstand zum Fadenkreuz), wird sie automatisch verfolgt – inklusive
  kleinem Vorhalt wegen der Schwebe-Bewegung – und das HUD markiert sie mit orangen
  Klammern und `LOCK`.
  Dauerfeuer erhitzt den Lauf: bei 100 % `OVERHEAT` (Zwangspause, bis die Hitze unter
  25 % gefallen ist). **Waffen-Feel (v0.9):** Jeder Schuss erzeugt ein kurzes HDR-
  Mündungsfeuer mit Punktlicht, Funken und Rauch, einen leichten Kamerarückstoß
  (`ChaseCamera`) und einen harten Knall; Treffer, Fehlschüsse und Abschüsse klingen
  verschieden.
- **Drohnen** (`Assets/Scripts/Combat/PracticeTarget.cs`, `DroneBrain.cs`): 12 Drohnen mit
  100 LP (22 Treffer), Respawn nach 8 s. Sie patrouillieren, greifen an (höchstens zwei
  gleichzeitig, kurze Feuerstöße mit Vorhalt) und schlagen nach einem Treffer Haken. Wer
  geradeaus fliegt, wird getroffen; wer kurvt, weicht den Schüssen aus. `Fights Back` am
  `DroneBrain` schaltet die Angriffe ab.
- **Eigener Rumpf** (`Assets/Scripts/Combat/JetHealth.cs`, `EnemyFire.cs`): 100 LP, repariert
  sich nach 6 s ohne Treffer. Bei 0 explodiert der Jet und startet nach 2 s neu, danach
  5 s Schutz.
- **Tempogefühl** (`Assets/Scripts/Flight/JetSpeedFx.cs`, `JetAudio`): Kondensstreifen an den
  Flügelspitzen ab etwa 3 g, Luftschlieren ab 800 km/h, Windrauschen, Nachbrenner-Grollen.
- **Effekte & Trefferfeedback** (`Assets/Scripts/Combat/CombatFx.cs`, HUD): Mündungsfeuer
  und Einschlagfunken; im HUD blitzen Trefferpfeile um das Fadenkreuz
  (weiß = Treffer, orange = Abschuss) und oben rechts wird die Abschusszahl gezählt.
- **Explosionen** (`Assets/Scripts/Combat/Explosions/`): acht Arten (Luft, Abschuss, Nachexplosion,
  Boden, Gebäude, Wrack, eigener Jet, Wasser), jede mit eigenem Profil. Aufbau: Blitz mit Licht,
  räumliche Feuerbälle mit scharfer Oberfläche (`Fireball.shader`), sichtbare Druckwelle, Funken,
  brennende Trümmer und Rauch, in dem es nachglüht. Drohnen zerbrechen in fünf brennende Teile. Am
  Boden bleiben Krater, Feuer und Rauchsäule. Die Schadenskarte (`DamageMap`) merkt sich jeden Ort:
  verbrannter Boden, umgestürzte und verkohlte Bäume, rußige Häuser mit zerbrochenen Fenstern. `ExplosionAudio` mischt den
  Ton, `BlastFeedback` stößt Kamera, Jetmodell und Gamepad an (unter 1500 m), `BlastFlash` blendet kurz.
- **Kamera** (`Assets/Scripts/Cameras/ChaseCamera.cs`): Verfolgerkamera mit Trägheit,
  kurzem Rückstoß-Kick bei jedem Schuss, teilweisem Mitrollen, Sichtfeld-Erweiterung
  bei Speed und Zoom beim Zielen. Hohe G-Last zoomt nicht; der G-Blackout
  dunkelt nur den Bildrand ab.
- **Sound** (`Assets/Scripts/Audio/`): CC0-Aufnahmen, geschichtet und mit berechnetem Bass ergänzt
  (Herkunft: `docs/AUDIO_LIZENZEN.md`). `JetAudio` Kanone, Treffer, Raketenstart; `MissileAudio` das
  Fauchen fliegender Raketen; `ExplosionAudio` Explosionen mit eigener Mischung für nah, mittel und fern;
  `EnvironmentEcho` misst mit wenigen Strahlen die Umgebung und lässt Stadt oder Berge antworten;
  `JetEngineAudio`, `AirflowAudio`, `FlybyAudio`, `WarningAudio` wie bisher. `MasterOutput` begrenzt die
  Summe und macht das Hören nach nahen Explosionen kurz dumpf.
- **HUD** (`Assets/Scripts/UI/FlightHud.cs`): Tempo- und Höhenskala neben dem Fadenkreuz,
  Kompassband oben, künstlicher Horizont mit Nicklinien, Rohrhitze unter dem Fadenkreuz,
  Rumpf/Schub/G unten links, Radar (3 km) unten rechts. Angreifer sind rot und größer
  markiert, außerhalb des Bildes zeigt ein Pfeil auf sie; bei Treffern zeigt ein Balken die
  Richtung des Schützen. Hilfe (`F1`) blendet sich nach 10 s aus.
- **Respawn** (`Assets/Scripts/Flight/JetRespawn.cs`): automatisch bei Bodenberührung
  (y < 2 m), Verlassen des Gebiets, Überschreiten der Maximalhöhe oder per `R`.
- **Szene**: 9 km × 9 km Landschaftsboden (Wiesen und Felder), Bergkulisse im Dunst außerhalb des Spielgebiets, 4,4 km Landebahn mit Markierungen,
  drei Großstädte im Stil von New York, Berlin und London mit Wahrzeichen, Flüssen und Verkehr,
  vier Vororte, 15 Dörfer, Höfe, Hügel und Berge (Aufprall zerstört den Jet), Wälder,
  Windräder, eine Burg, Fliegerhorst mit Hangars, Tower und Radar, räumliche Wolken, vier Wetterlagen, Dunst, Bloom.
- **Jet** (`Assets/Editor/JetMeshFactory.cs`, `Assets/Prefabs/PlayerJet.prefab`):
  prozedurales Low-Poly-Jagdflugzeug mit Rumpf, Bubble-Canopy, gepfeilten Flügeln,
  Höhen- und Seitenleitwerken, seitlichen Lufteinläufen, Zwillingsdüsen und Kanonenrohren.
  Paneltextur mit Nieten und Staffelstreifen, Afterburner-Flammen mit HDR-Glow-Billboards
  und Düsenlichtern, die auf Schub und Nachbrenner reagieren.

## Projektstruktur

```
Assets/
  Art/Materials, Art/Textures   generierte Materialien & Prozedur-Texturen
  Art/Meshes/SM_PlayerJet.asset generiertes Jet-Mesh
  Editor/PrototypeSceneBuilder.cs  baut Materialien, Mesh, Prefabs und Szene
  Editor/JetMeshFactory.cs      Low-Poly-Jet- und Flammen-Geometrie
  Editor/WorldMeshFactory.cs    Bergkulisse
  Editor/StructureMeshFactory.cs Fliegerhorst, Tore, Bausteine für Gebäude
  Editor/CityMeshFactory.cs     Straßenraster, Häuserblöcke je Stadtstil, Verkehr, Wälder
  Editor/Landscape.cs           Geländehöhen, Flussbetten, Waldverteilung
  Editor/CountrysideFactory.cs  Dörfer, Höfe, Wälder, Windräder, Burg
  Editor/SurfacePainter.cs      Texturen für Fassaden, Läden, Jet, Bäume, Wasser
  Editor/CityLandmarks.cs       Hochhaustypen und Wahrzeichen
  Editor/MeshSimplifier.cs      meshoptimizer-Anbindung (vereinfacht die Berge)
  ThirdParty/                   FastNoiseLite (MIT), meshoptimizer (MIT), Ports/ (siehe docs/BIBLIOTHEKEN.md)
  Editor/DesignShotTool.cs      Vergleichs-Screenshots nach Logs/DesignShots
  Prefabs/PlayerJet.prefab      Platzhalter-Jet
  Prefabs/PracticeTarget.prefab Übungsdrohne
  Scenes/FlightPrototype.unity  Spielbare Szene
  Scripts/
    Core/     HealthPool (Lebenspunkte)
    Audio/    Triebwerk, Luftstrom, Vorbeiflüge, Warnung, Kampfgeräusche, Echo, Begrenzer
    Flight/   JetInputReader, JetFlightModel, FlightEnvelope, PathLoad, JetRespawn, JetVisual, JetSpeedFx, JetVapour, JetControlSurfaces
    Combat/   JetGun, JetMissiles, JetBomb, BombRules, MissileGuidance, Ballistics, FallingWrecks, JetHealth, PracticeTarget, DroneBrain, EnemyFire, CombatFx, Explosions/
    Cameras/  ChaseCamera, BlastShake, BlastFeedback
    UI/       FlightHud
    World/    Verkehr, Wetter, Luftverkehr, PerformanceGuard
  Tests/EditMode/               automatische Tests (JetWars → Run Tests)
  Settings/   URP-Konfiguration (nicht löschen)
```

## Feintuning

Alle Werte sind im Inspector einstellbar (Objekt im Play-Modus anklicken und live ändern):

- **JetFlightModel → Envelope**: `Turn Realism` (0 = altes Gefühl, 1 = echt, Standard 0,35),
  `Load Limit` (G-Grenze über dem Tempo), `Turn Drag`, `Brake Turn Drag`, `Path Response`
  (kleiner = schwerer), `Stall Warning Speed`, `Stall Nose Rate`.
- **JetVapour**: `Start G`, `Full G`, `Cone From/To Speed`. **JetControlSurfaces**: Ausschläge.
- **JetFlightModel**: `Pitch Rate`, `Max Bank Angle`, `Max Roll Rate`, `Bank Roll Gain`,
  `Bank To Turn Rate`, `Rotation Response`, `Velocity Align Rate`, `Top Speed`,
  `Max Thrust Acceleration`, `Afterburner Acceleration`, `Gravity Influence`, `Stall Speed`,
  `Enable Roll Maneuver`, `Roll Maneuver Rate` (Grad/s, Standard 430),
  `Roll Maneuver Ease Angle` (Abbremsbereich vor Waagerecht, Standard 60°),
  `Max Pull G` und `Energy Bleed Per G` (wirken nur noch bei `Turn Realism` nahe 0; zusätzliche G bei vollem Ziehen und Top-Speed, Standard 8; Fahrtverlust pro G über 1 in m/s², Standard 1,4),
  `Manual Roll Control` (Startmodus: aus = Bank-Assist, an = direkte Rollrate; umschaltbar mit `C`/`LB`),
  `Airbrake Deceleration` (zusätzliche Bremsverzögerung in m/s², Standard 45; bleibt
  bei Dauerhalten oberhalb der Stallgeschwindigkeit),
  `Airbrake Turn Boost` (Nick-/Kurven-Boost beim Bremsen, Standard 1,3),
  `Airbrake Align Boost` (schnellere Ausrichtung der Flugbahn, Standard 1,4),
  `Blackout Start G` (Schwellwert, Standard 7,4), `Blackout Build Rate` (Aufbau pro Sekunde,
  Standard 0,25), `Blackout Recovery Rate` (Erholung pro Sekunde, Standard 0,8),
  `Blackout Pitch Penalty` (Nick-Verlust bei 100 %, Standard 0,1),
  `Direct Turn Rate` (sofortiges Gieren mit A/D, Standard 16), `Aim Pitch Scale` / `Aim Bank Scale`
  (feinere Steuerung beim Zielen), `Steer Assist Rate` / `Steer Assist Gain` (Zielhilfe, 0 = aus).
- **JetInputReader**: `Auto Throttle Rate`, `Invert Pitch`, `Key Start Deflection` /
  `Key Ramp Time` (kurzer Tipp = kleine Korrektur, Halten = voller Ausschlag), Gamepad-Deadzone.
- **JetGun**: `Fire Rate`, `Muzzle Velocity`, `Spread Degrees`, `Tracer Life Time`,
  `Tracer Width`, `Tracer Time`, `Damage Per Round`, `Heat Per Round`,
  `Cooling Per Second`, `Overheat Recovery`, `Reticle Viewport Y`, `Convergence Distance`,
  `Aim Assist Angle`, `Max Aim Range`, `Target Radius`, `Hit Radius` (Beinahe-Treffer zählen).
- **PracticeTarget**: `Max Health`, `Respawn Delay`, `Flash Duration`, `Hover Amplitude`,
  `Hover Speed`, `Spin Speed` (0 = stehende Ziele), `Spawn Anim Duration`.
- **ChaseCamera**: `Offset`, `Look Ahead`, `Roll Follow`, `Base Fov`, `Aim Fov`,
  `Fov Per Speed`, `High G Fov Narrowing` (Tunnelblick-Anteil bei hoher G-Last, Standard 0 = aus),
  `Blackout Fov Narrowing` (zusätzliche Verengung bei G-Blackout, Standard 0 = aus),
  `Recoil Kick`, `Recoil Pitch`, `Recoil Recovery`, `Recoil Max` (Kamerarückstoß).
- **JetAudio**: `Master Volume`, `Gun Volume`, `Gun Tail Volume`, `Hit/Miss/Kill Volume`, `Missile Volume`
- **EnvironmentEcho**: `City Volume`, `Hill Volume`. **MissileAudio**: `Volume`
- **MasterOutput** (an der Kamera): `Drive` (dichter und lauter), `Ceiling` (höchster Pegel), `Dull Hearing` (0 = aus)
- **Explosionen**: je Art ein Profil in `Assets/Settings/Explosions` (`Fireball Size`, `Smoke Size`,
  `Smoke Life`, `Drops`, `Burn Seconds`, `Damage Radius`, `Small Fires`, `Shake` …). Ein Szenenbau überschreibt sie nicht;
  **JetWars → Reset Explosion Profiles** stellt die Startwerte wieder her.
- **ExplosionDirector**: `Explosion Scale` (alle Explosionen größer oder kleiner), `Max Fires`. **ExplosionAudio**: `Volume`, `Pressure` (Bass), `Shock` (Dämpfen der übrigen Töne), `Piece Volume` (aufschlagende Wrackteile).
- **BlastFeedback** (an der Kamera): `Explosion Shake` (0 = aus), `Jet Jolt`, `Smoke Tremble`, `Gamepad Rumble`
- **BlastFlash**: `Explosion Flash` (0 = aus), `Extra Exposure`, `Recover Seconds`
- **JetEngineAudio**: `Engine Volume`, `Afterburner Volume`, `Ignite Volume`
- **AirflowAudio**: `Rush Volume`, `Buffet Volume`, `Brake Volume`
- **JetVisual**: `Cruise/Afterburner Flame Length`, `Cruise/Afterburner Emission`,
  `Cruise/Afterburner Light Intensity`, `Flicker Amount`, `Length Sharpness`.
- **JetRespawn**: `Spawn Speed`, `Min/Max Altitude`, `World Half Extent`.

## Bisherige Versionen

1. Fluggefühl mit dir abstimmen (Feedback zum Prototyp). – erledigt (v0.2)
2. Ziele & Schaden: Platzhalter-Drohnen, Trefferfeedback, Überhitzung. – erledigt (v0.3)
3. Flugdynamik: 360°-Rollen/Barrel Rolls, Gegensteuerung, HUD- und Hilfe-Update. – erledigt (v0.4)
4. Flugdynamik II: G-Last, Energieverlust in harten Kurven, G-Anzeige, Tunnelblick. – erledigt (v0.5)
5. Flugdynamik III: Rollen jederzeit unterbrechen (manuelle Kontrolle, Skill-Moment). – erledigt (v0.6)
6. Flugdynamik IV: Umschaltbarer Spieler-Stil (Bank-Assist vs. direkte Manuell-Rolle, freie Schräglage). – erledigt (v0.7)
7. Flugdynamik V: Luftbremse für Energie-/Tempo-Skill und G-Blackout (Tunnelblick + Autoritätsverlust). – erledigt (v0.8)
8. Realismus-Pass: Waffen-Feel (Mündungsfeuer, Rückstoß, Sound), Jet- und Weltgrafik. – erledigt (v0.9)
9. Design-Pass: Landschaft, Berge, Wolken, Flammen, Zielmarker, ruhigere Kamera. – erledigt (v0.10)
10. Neues HUD, Drohnen mit Gegenwehr, Gebäude, Tempogefühl. – umgesetzt (v0.11)
11. Direktere Steuerung, Zielhilfe, Großstadt mit Straßennetz. – umgesetzt (v0.12)
12. New York, London und Berlin mit Wahrzeichen. – umgesetzt (v0.13)
13. Hügelige Landschaft mit Dörfern und Wäldern. – umgesetzt (v0.14)
14. Neuer Jet, Fassaden mit Relief, Läden, Dachaufbauten, texturierte Bäume, FPS-Anzeige. – umgesetzt (v0.15)
15. Runde, verdrehte und gestufte Hochhäuser, Erker, gewachsene Stadtränder. – umgesetzt (v0.16)
16. Tiefe Sonne, Wolkenschatten, Verkehr, Boote, Hubschrauber, Dampf. – umgesetzt (v0.17)
17. Lenkraketen, Wracks, beleuchtete Wolken, Sonnenblendung, FPS-Schutz. – umgesetzt (v0.18)
18. Realistischere Kanone und Raketen, Tests, Dokumentation. – umgesetzt (v0.19)
19. Grafik-Umbau Teil 1: Himmel, Wolken, Wetter, Wasser, Jet, Drohnen, Effekte (`docs/GRAFIK.md`). – umgesetzt
20. Flugphysik: Kurvenrate nach Tempo, ehrliche G-Last, Strömungsabriss, Dampf. – umgesetzt (v0.22)
21. Explosionen nach Arten, Brände, Raketenschweif, Ton in Schichten, Kamerastoß. – im Spiel noch zu prüfen (v0.23)
22. Sound: neue Aufnahmen in Schichten, Echo der Umgebung, Druckwelle, Begrenzer. – im Spiel noch zu prüfen (v0.24, an große Explosionen angepasst in v0.26)
23. Gewaltige Explosionen: räumliches Feuer, doppelte Größe, Druckwelle, Zerstörung, Blendung. – im Spiel noch zu prüfen (v0.25)
24. Grafik-Stufe 1: weiße Flecken hinter den Düsen behoben, Heck geschlossen, helle Raketenenden, Hilfe verdeckt nichts mehr. – im Spiel noch zu prüfen (v0.27)
25. Zerstörung, Stufe 1: Feuer mit Tiefe, Feuerschein, Schadenskarte, Wald, Boden und Häuser reagieren. – im Spiel noch zu prüfen (v0.28)

Wie es weitergeht, steht in der [Roadmap](docs/ROADMAP.md).
