# JetWars

Ein 3D-Kampfjet-Spiel mit riesiger persistenter Welt, zwei Fraktionen, eroberbaren
Hangars, Missionen, Koop + PvP und frei designbaren Jets. Setting: reale moderne Jets.
Engine: **Unity 6000.7 LTS** (URP, Input System), Sprache: **C#**.

Aktueller Stand: **Flugprototyp (v0.7)**. Ein Platzhalter-Jet fliegt über eine
Testlandschaft mit Gitter-Boden, Landmarken und Toren, schießt mit Zielhilfe auf
Übungsdrohnen, fliegt volle 360°-Rollen (Barrel Rolls, jederzeit manuell unterbrechbar),
kann zwischen Bank-Assist und direktem Manuell-Roll umschalten und verliert in harten
Kurven Fahrt und gewinnt G-Last.

## Starten

1. Unity Hub öffnen → **Add / Add project from disk** → diesen Ordner auswählen.
   (Installierte Editor-Version: `6000.7.1f1`, Linux-Editor mit Windows-Build-Support.)
2. Projekt öffnen, warten bis der erste Import fertig ist.
3. Szene `Assets/Scenes/FlightPrototype.unity` öffnen (wird normalerweise automatisch geladen).
4. **Play** drücken. Die Maus wird gefangen – mit `Esc` gibt man sie im Editor wieder frei,
   ein Linksklick holt sie zurück ins Spiel.

Die Szene wird per Menü **JetWars → Build Flight Prototype Scene** komplett aus Code neu
erzeugt (Materialien, Platzhalter-Jet-Prefab, Welt). Alles Generierte kann jederzeit
gefahrlos gelöscht und neu gebaut werden.

## Steuerung

Fliegen geht nur mit **WASD**, die Maus ist für Schießen und Zielen reserviert.

| Aktion | Maus + Tastatur | Gamepad |
|---|---|---|
| Nase runter / Sturz | `W` | Linker Stick hoch |
| Nase hoch / Steigen | `S` | Linker Stick runter |
| Links kurven | `A` halten | Linker Stick links |
| Rechts kurven | `D` halten | Linker Stick rechts |
| Rolle links (360°, Barrel Roll) | `A` doppelt tippen oder `Q` | D-Pad links |
| Rolle rechts (360°, Barrel Roll) | `D` doppelt tippen oder `E` | D-Pad rechts |
| Rolle abbrechen (manuell weitersteuern) | Gegenrichtung (`A`/`D`, `Q`/`E`) oder Roll-Taste erneut | D-Pad-Gegenrichtung / erneut |
| Roll-Modus: Bank-Assist / Manuell | `C` | `LB` |
| Feuer (Bordkanone) | Linke Maustaste | `RT` |
| Zielen (Zoom + enges Fadenkreuz) | Rechte Maustaste | `LT` |
| Nachbrenner | `Shift` | `RB` |
| Reset (Spawn) | `R` | Start |
| Pitch umkehren (`W` = Nase hoch) | `I` | – |
| Hilfe ein/aus | `F1` | – |

- **Schub ist automatisch**: Der Schub läuft von allein auf 100 %, `Shift` schaltet den
  Nachbrenner dazu.
- **A/D kurvt, nicht nur rollt**: Der Jet legt sich in die Kurve (bis 60° Schräglage) und
  dreht sich von selbst in die Richtung; lässt du `A`/`D` los, richtet er sich wieder gerade.
  Mit `S` ziehst du die Kurve enger.
- **Rolle / Barrel Roll**: `A` oder `D` zweimal schnell hintereinander tippen (oder `Q`/`E`)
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
    lässt sich auch hier per Doppeltipp/`Q`/`E` starten und jederzeit unterbrechen; der
    Modus-Wechsel bricht eine laufende Rolle sofort ab und übergibt die Kontrolle.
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
  bis ca. 9 g bei voller Fahrt und vollem Ziehen) und kosten zusätzlich Fahrt
  (induzierter Widerstand). Reine Rollen bleiben bei 1 g und kosten keine Energie;
  Nachbrenner gleicht den Verlust in Kurven wieder aus. Wer zu langsam wird, verliert
  Kurvenleistung wie gehabt über die Geschwindigkeits-Autorität.
- **Eingabe** (`Assets/Scripts/Flight/JetInputReader.cs`): WASD, Maus für Feuer/Zielen,
  optionaler Nachbrenner; Doppeltipp auf `A`/`D` oder `Q`/`E` für die Rolle, D-Pad am
  Gamepad; alles auch per Gamepad.
- **Bordkanone** (`Assets/Scripts/Combat/JetGun.cs`): Platzhalter-Zwillingskanone mit
  15 Schuss/s im Wechsel aus zwei Mündungen, gepoolten Leuchtspur-Tracern mit HDR-Glühen
  und echten Einschlägen (jede Kugel wird pro Frame gegen die Welt gestrahlt).
  **Zielhilfe:** Die Kugeln fliegen nicht mehr stur geradeaus, sondern konvergieren auf den
  Punkt unter dem Fadenkreuz (700 m, bzw. die Weltoberfläche darunter). Kommt eine Drohne
  ins Visier (bis 4° Abstand zum Fadenkreuz), wird sie automatisch verfolgt – inklusive
  kleinem Vorhalt wegen der Schwebe-Bewegung – und das HUD markiert sie mit orangen
  Klammern und `LOCK`.
  Dauerfeuer erhitzt den Lauf: bei 100 % `OVERHEAT` (Zwangspause, bis die Hitze unter
  25 % gefallen ist). Noch ohne Sound und Mündungseffekte.
- **Übungsziele** (`Assets/Scripts/Combat/PracticeTarget.cs`): 12 schwebende Drohnen
  entlang der Strecke ab dem Start, mit Leuchtkern und roten Flügeln. Treffer lassen sie
  weiß aufblitzen und kosten Leben (100 LP, 12 Schaden pro Kugel ≈ 9 Treffer); bei 0
  explodieren sie (Feuerball, Funken, Rauch) und erscheinen nach 4 s neu.
- **Effekte & Trefferfeedback** (`Assets/Scripts/Combat/CombatFx.cs`, HUD): Partikel-
  Explosionen und Einschlagfunken; im HUD blitzen Trefferpfeile um das Fadenkreuz
  (weiß = Treffer, orange = Abschuss) und oben rechts wird die Abschusszahl gezählt.
- **Kamera** (`Assets/Scripts/Cameras/ChaseCamera.cs`): Verfolgerkamera mit Trägheit,
  teilweisem Mitrollen, Sichtfeld-Erweiterung bei Speed, Zoom beim Zielen und leichtem
  Tunnelblick ab etwa 4 g.
- **HUD** (`Assets/Scripts/UI/FlightHud.cs`): km/h, Höhe, Schub, GUN-Status, Hitze,
  G-Last (`G`-Leiste, grün bis 5,5 g, gelb bis 7,5 g, rot darüber), Fadenkreuz
  mit Banklinie (beim Zielen enges Zielkreuz + `AIM`), `ROLL`-Anzeige während einer Rolle,
  `LOCK`-Klammern um das verfolgte Ziel, `MANUAL ROLL`-Modusanzeige, Warnungen
  (PULL UP / STALL), Hilfe (`F1`).
- **Respawn** (`Assets/Scripts/Flight/JetRespawn.cs`): automatisch bei Bodenberührung
  (y < 2 m), Verlassen des Gebiets, Überschreiten der Maximalhöhe oder per `R`.
- **Szene**: 9 km × 9 km Gitterboden, 110 Landmarken, 5 Tore, Sonne, Nebel, Bloom.
- **Jet**: Platzhalter aus Primitives als Prefab (`Assets/Prefabs/PlayerJet.prefab`),
  inkl. Afterburner-Flammen, die mit Schub und Nachbrenner reagieren.

## Projektstruktur

```
Assets/
  Art/Materials, Art/Textures   generierte Materialien & Gittertextur
  Editor/PrototypeSceneBuilder.cs  baut Prefab, Materialien und Szene
  Prefabs/PlayerJet.prefab      Platzhalter-Jet
  Prefabs/PracticeTarget.prefab Übungsdrohne
  Scenes/FlightPrototype.unity  Spielbare Szene
  Scripts/
    Flight/   JetInputReader, JetFlightModel, JetRespawn, JetVisual
    Combat/   JetGun, PracticeTarget, CombatFx
    Cameras/  ChaseCamera
    UI/       FlightHud
  Settings/   URP-Konfiguration (nicht löschen)
```

## Feintuning

Alle Werte sind im Inspector einstellbar (Objekt im Play-Modus anklicken und live ändern):

- **JetFlightModel**: `Pitch Rate`, `Max Bank Angle`, `Max Roll Rate`, `Bank Roll Gain`,
  `Bank To Turn Rate`, `Rotation Response`, `Velocity Align Rate`, `Top Speed`,
  `Max Thrust Acceleration`, `Afterburner Acceleration`, `Gravity Influence`, `Stall Speed`,
  `Enable Roll Maneuver`, `Roll Maneuver Rate` (Grad/s, Standard 320),
  `Roll Maneuver Ease Angle` (Abbremsbereich vor Waagerecht, Standard 60°),
  `Max Pull G` (zusätzliche G bei vollem Ziehen und Top-Speed, Standard 8),
  `Energy Bleed Per G` (Fahrtverlust pro G über 1 in m/s², Standard 1,4),
  `Manual Roll Control` (Startmodus: aus = Bank-Assist, an = direkte Rollrate; umschaltbar mit `C`/`LB`).
- **JetInputReader**: `Auto Throttle Rate`, `Invert Pitch`, `Roll Double Tap Window`
  (Sekunden, Standard 0,3; 0 = Doppeltipp aus), Gamepad-Deadzone.
- **JetGun**: `Fire Rate`, `Muzzle Velocity`, `Spread Degrees`, `Tracer Life Time`,
  `Tracer Width`, `Tracer Time`, `Damage Per Round`, `Heat Per Round`,
  `Cooling Per Second`, `Overheat Recovery`, `Reticle Viewport Y`, `Convergence Distance`,
  `Aim Assist Angle`, `Max Aim Range`, `Target Radius`.
- **PracticeTarget**: `Max Health`, `Respawn Delay`, `Flash Duration`, `Hover Amplitude`,
  `Hover Speed`, `Spin Speed` (0 = stehende Ziele), `Spawn Anim Duration`.
- **ChaseCamera**: `Offset`, `Look Ahead`, `Roll Follow`, `Base Fov`, `Aim Fov`,
  `Fov Per Speed`, `High G Fov Narrowing` (Tunnelblick-Anteil bei hoher G-Last, 0 = aus).
- **JetRespawn**: `Spawn Speed`, `Min/Max Altitude`, `World Half Extent`.

## Nächste Schritte (grob)

1. Fluggefühl mit dir abstimmen (Feedback zum Prototyp). – erledigt (v0.2)
2. Ziele & Schaden: Platzhalter-Drohnen, Trefferfeedback, Überhitzung. – erledigt (v0.3)
3. Flugdynamik: 360°-Rollen/Barrel Rolls, Gegensteuerung, HUD- und Hilfe-Update. – erledigt (v0.4)
4. Flugdynamik II: G-Last, Energieverlust in harten Kurven, G-Anzeige, Tunnelblick. – erledigt (v0.5)
5. Flugdynamik III: Rollen jederzeit unterbrechen (manuelle Kontrolle, Skill-Moment). – erledigt (v0.6)
6. Flugdynamik IV: Umschaltbarer Spieler-Stil (Bank-Assist vs. direkte Manuell-Rolle, freie Schräglage). – erledigt (v0.7)
7. Realismus-Pass: Waffen-Feel (Mündungsfeuer, Rückstoß, Sound), Jet- und Weltgrafik.
8. Baukasten für Jets (Prefab-Teile) + Hangar.
9. Online-Grundlage (FishNet), Gefechtszonen, Strategiekarte.
10. Fraktionen, Eroberung, Missionen, Wingmen, Progression.
