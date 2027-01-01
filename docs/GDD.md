# Game Design

Beschreibt, was es im Spiel gibt. Geplantes steht in [ROADMAP.md](ROADMAP.md).

## Spielidee
Arcade-Luftkampf in modernen Jets über einer dicht bebauten Landschaft. Der Jet reagiert sofort, trotzdem sollen Tempo und Kurven echte Entscheidungen sein.

**Fernziel:** zwei Fraktionen, eroberbare Hangars, Koop und PvP, eigene Jets. Beginnt erst nach der kleinen Kampagne (M5).

## Was der Spieler heute tut
Frei fliegen und 12 Drohnen jagen. **Es gibt noch kein Ziel, keinen Sieg und keine Niederlage.** Das ändert M1.

## Flug
- Automatischer Schub bis 340 m/s (1224 km/h), Nachbrenner und Luftbremse.
- `A`/`D` legt den Jet in die Kurve, beim Loslassen richtet er sich auf. `Q`/`E` rollt einmal ganz herum.
- **Tempo entscheidet über die Kurve:** Am besten dreht der Jet bei 864 km/h, im HUD mit „KURVE“ markiert. Schneller werden die Kurven weiter, langsamer dreht er schlechter.
- Harte Kurven kosten Tempo, ein Sturzflug bringt es zurück. Zu lange hohe G-Last verdunkelt den Bildrand.
- Mit der Luftbremse dreht der Jet enger, verliert aber stark Tempo. Zu lange gehalten: Rütteln und Warnung, mit `S` dazu sinkt schließlich die Nase. Loslassen und Gas geben hilft. Trudeln gibt es nicht.
- Sichtbar: bewegte Ruder, Dampf auf den Flügeln, lange Linien an den Flügelspitzen, Dampfkegel beim Beschleunigen durch die Schallgrenze.
- An Hügeln und Bergen zerschellt der Jet, durch Gebäude fliegt er noch hindurch.

## Waffen
| | Kanone | Lenkrakete | Atombombe |
|---|---|---|---|
| Taste | linke Maustaste | Leertaste, `F`, mittlere Maustaste | `B`, Gamepad `Y` |
| Schaden | 4,7 pro Treffer, 60 Schuss/s | 550 | zerstört jede Drohne bis 1600 m |
| Grenze | überhitzt | 6 geladen, je 5 s Nachladen | 1 geladen, 25 s Nachladen |
| Ziel | Zielhilfe bis 7° | Ziel 0,9 s im Blick halten | fällt ungelenkt auf den Ring im Bild |

- **Kanone:** Die Läufe drehen in 0,25 s hoch, jede zweite Kugel leuchtet. Kugeln fallen durch die Schwerkraft, das Visier gleicht das aus.
- **Rakete:** fällt 0,3 s vom Flügel, zündet, brennt 3,2 s und gleitet dann ohne Flamme und Rauch weiter. Je schneller sie ist, desto weiter werden ihre Kurven. Unter etwa 500 m geht sie öfter daneben.
- **Atombombe:** wird nach vorn ausgestoßen, damit man den Einschlag vor sich sieht. Die Druckwelle zerstört Drohnen erst, wenn sie ankommt. Dem eigenen Jet schadet sie nicht.
- **Bewusst nicht realistisch:** Zielhilfe, Trefferradius und die Verzögerung von Explosionsgeräuschen (höchstens 0,6 s).

## Sound
- **Rangfolge:** Warnungen, Explosionen, eigene Kanone, Raketen, dann Triebwerk und Wind. Lautes schiebt Leises kurz weg.
- **Der Ort ist hörbar:** kurzes, hartes Echo in der Stadt, langes Rollen zwischen Bergen, fast nichts in 2000 m Höhe.
- **Treffer** sind hell und kurz, **Fehlschüsse** dumpf, ein **Abschuss** ist ein schwerer metallischer Schlag, der sofort kommt.
- **Ein Abschuss hat einen Höhepunkt:** Kleine Nachexplosionen dürfen das Auseinanderbrechen nicht übertönen. Abgebrochene Teile schlagen hörbar auf.
- **Druckwelle:** Nah an einer Explosion (Abschuss unter etwa 560 m, kleinere ab 400 m) wird das Hören kurz dumpf und kommt zurück. Kein Pfeifen. Knall und Wackeln kommen gleichzeitig.

## Explosionen
Ziel: Jeder Treffer soll gewaltig wirken. Feuer und Rauch sind deshalb viel größer als in echt.
- **Ein Abschuss dauert 3 bis 5 Sekunden:** Treffer, kurze Pause, 3 bis 6 Nachexplosionen, Auseinanderbrechen in fünf brennende Teile, brennender Absturz, Einschlag.
- **Auf einen Blick unterscheidbar:** Luft = runder Feuerball, Boden = dunkle Erdfontäne, Gebäude = heller Staub von der Wand weg, Wasser = weiße Gischt ohne Brand.
- **Größe:** Der Feuerball eines Abschusses ist etwa 150 m breit, der Rauch etwa 300 m. Aus 800 m füllt das Feuer rund 15 % der Bildhöhe.
- **Spüren:** Der Blitz blendet sofort, höchstens dreimal pro Sekunde. Stoß, Vibration und Knall kommen gemeinsam mit der Druckwelle: unter 300 m brutal, bei 800 m spürbar, ab 1500 m nichts mehr. Im Rauch zittert das Bild leicht nach.
- **Abwechslung:** fünf Anordnungen je Art, nie dieselbe zweimal hintereinander.
- **Spuren:** Die Welt merkt sich bis zu 128 Einschläge bis zum Ende von Play, auch nach `R`. Ein Absturz verwüstet rund 95 m im Umkreis, eine Rakete am Boden 62 m, am Gebäude 78 m, die Atombombe 520 m.
- **Wald:** In der Mitte bleibt nichts stehen, weiter außen liegen verkohlte Stämme, am Rand brennen Bäume. Die Druckwelle biegt alles dahinter.
- **Stadt:** Fassaden werden schwarz, Fenster zerbrechen, hinter einigen brennt es. Nur die Atombombe drückt Häuser zu Schutt zusammen: in der Mitte ganz, nach außen immer weniger. Bei anderen Treffern stürzen sie noch nicht ein (Zerstörung, Stufe 2).
- **Atompilz:** steigt in 15 s auf rund 950 m und verweht nach etwa einer Minute.
- **Feuerschein:** färbt Boden, Häuser und Bäume bis etwa 300 m orange und flackert.
- **Brände:** höchstens 8 große und 48 kleine gleichzeitig, der älteste geht weich aus.
- **Raketenschweif:** fest und weiß, bleibt mindestens 10 s stehen. Schaden, Lenkung und Trefferradius sind davon unberührt.

## Drohnen
100 Lebenspunkte, Rückkehr nach 8 s. Drei Zustände: Patrouille, Angriff, Ausweichen. Höchstens zwei greifen gleichzeitig an. Nach einem Neustart ist der Spieler 5 s geschützt.

## Eigener Jet
100 Lebenspunkte, repariert sich nach 6 s ohne Treffer. Neustart 2 s nach der Zerstörung.

## Wetter und Bild
Vier Wetterlagen mit räumlichen Wolken (`F3`). Wolkenqualität (`F4`) und Bewegungsunschärfe (`F5`) und Spiegelung im Wasser (`F6`) sind einstellbar; die Unschärfe pausiert beim Zielen.

## Vorlieben (vom Projektinhaber entschieden)
- Der Zoom beim Zielen bleibt.
- Explosionen schütteln und blenden (unter 1500 m). Nur die Darstellung bewegt sich: Flugbahn und Zielpunkt bleiben stabil, kein Zoom, keine Zeitlupe. `Explosion Shake` und `Explosion Flash` auf 0 schalten es ab.
- Rollen nur mit `Q` und `E`, kein Doppeltippen.
