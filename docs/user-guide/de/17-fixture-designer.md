# 17. ATLab Fixture Designer

Mit ATLab Fixture Designer entwerfen Sie aus der KiCad-Platine des Prüflings einen Nadeladapter (Nadelbett) für den Test Interface Adapter. Sie legen fest, welche Pads eine Prüfnadel bekommen, von welcher Seite und mit welchem Nadeltyp, und verdrahten jede Prüfnadel mit einem Pin der Test-Hardware. Dazu kommen Fangstifte, Vorzentrierungsstifte, Stützstifte und Niederhalter.

Der Fixture Designer prüft den Entwurf laufend auf Fehler, etwa Kurzschlüsse zwischen Netzen, zu eng stehende Prüfnadeln oder Stifte, die auf ein Bauteil treffen. Für den Bau erstellt er ein Aufbaublatt, für die Fertigung Zeichnungen und 3D-Modelle der Platten.

Der Fixture Designer ist ein eigenes Programm und wird zusammen mit ATLab installiert. Er liest KiCad-Platinen, verändert sie aber nie.

![ATLab Fixture Designer](images/Designer_Overview_de.png)

## Voraussetzungen

- Eine KiCad-Platinendatei (`.kicad_pcb`), gespeichert mit **KiCad 6 oder neuer**. Platinen aus KiCad 5 oder älter in einer aktuellen KiCad-Version öffnen und erneut speichern.
- Der Nadeladapter wird für den **compact Test Interface Adapter** (Geräte-ID `0xA101`) und seinen prüflingsseitigen Stecker J101 (DIN 41612, 3×32) entworfen.

Der Fixture Designer wird über das Startmenü (**ATLab Fixture Designer**) oder aus dem Unterordner `FixtureDesigner` des Programmordners gestartet (`ATLab.FixtureDesigner.exe`, unter Linux `ATLab.FixtureDesigner`). Das Installationsprogramm verknüpft `.atlabfix`-Dateien mit ihm, ein Doppelklick auf eine Nadeladapter-Datei öffnet sie also.

## Einen Nadeladapter beginnen

Ohne geöffneten Nadeladapter zeigt der Fixture Designer einen Willkommensbildschirm mit **Neu aus Platine…** und **Öffnen…**.

| Aktion | Vorgehen |
|--------|----------|
| Neuer Nadeladapter | **Neu aus Platine…** oder `Strg+N`, dann die `.kicad_pcb`-Datei wählen |
| Nadeladapter öffnen | **Öffnen…** oder `Strg+O`, dann eine `.atlabfix`-Datei wählen (eine `.kicad_pcb`-Datei beginnt einen neuen Nadeladapter) |
| Drag & Drop | Nadeladapter- oder Platinendatei auf das Fenster ziehen |
| Kommandozeile | `ATLab.FixtureDesigner.exe <Datei>` öffnet den Nadeladapter oder die Platine beim Start |

Ein neuer Nadeladapter übernimmt Name, Prüflingsname und Revision aus dem Schriftfeld der Platine. Sie lassen sich auf der Registerkarte **Allgemein** ändern.

## Arbeitsablauf

Die Registerkarten rechts folgen der Reihenfolge der Arbeit:

| Registerkarte | Was dort geschieht |
|---------------|--------------------|
| [Allgemein](#registerkarte-allgemein) | Name, Prüfling, Ersteller und Notizen; die Lagen der Zeichnungen im Aufbaublatt |
| [Pads](#registerkarte-pads) | Die zu kontaktierenden Pads finden |
| [Prüfnadeln](#registerkarte-prüfnadeln) | Die Prüfnadeln mit Nadeltyp und Position; die Nadeltypen |
| [Verdrahtung](#registerkarte-verdrahtung) | Verbindungen jeder Prüfnadel, Bauteile zwischen Platine und Test-Hardware sowie zusätzliche Verdrahtung |
| [Test-Hardware](#registerkarte-test-hardware) | Die Pins von J101 mit ihren Prüfnadeln und Netzen |
| [Mechanik](#registerkarte-mechanik) | Fangstifte, Vorzentrierungsstifte, Stützstifte und Niederhalter |
| [Prüfungen](#prüfungen) | Die im Entwurf gefundenen Probleme |
| [Fertigung](#registerkarte-fertigung) | Platten, Höhen und Plattenumrisse. Die Fertigungsdateien schreibt der [Export](#export) in der oberen Leiste. |

## Die Platinenansicht

Links ist die Platine mit Umriss, Pads und Bohrungen zu sehen. Die Legende über der Platine nennt, was gezeichnet ist: Prüfnadeln, Fangstifte, Vorzentrierungsstifte, Stützstifte, Niederhalter, die Durchbrüche in den Platten und in einer eigenen Zeile die Umrisse aller Platten. Sie sind gestrichelt und haben dieselben Farben wie im Aufbaublatt; wo sich Platten einen Umriss teilen, wechseln sich ihre Farben ab. Pads der Oberseite sind orange, Pads der Unterseite blau; die nicht betrachtete Seite ist blass dargestellt. Auf der Registerkarte Verdrahtung steht neben der Platine die [Verbindungsauswahl](#verbindungsauswahl).

| Option | Bedeutung |
|--------|-----------|
| **Unten** | Die Platine von unten gesehen, **gespiegelt**, wie die Platten unter der Platine sie sehen. Die übliche Ansicht für einen Nadeladapter. |
| **Oben** | Die Platine von oben gesehen, wie in KiCad. |

**Lagen** öffnet die Liste der KiCad-Lagen der Platine: Kupfer mit Leiterbahnen, Durchkontaktierungen und Flächen, Bestückungsdruck, Lötstopplack, Lotpaste, Fertigung, Bauteilfläche (Courtyard) und die Benutzerlagen, dazu Pads oben, Pads unten und Bohrungen. Die anzuzeigenden Lagen ankreuzen; **Alle anzeigen** / **Alle ausblenden** schalten alle um. Ein Klick auf das Farbfeld einer Lage gibt ihr eine andere Farbe; **Standardfarben** stellt die Farben von KiCad wieder her. Auswahl und Farben werden für alle Platinen gemerkt. Standardmäßig sind Pads, Bohrungen und beide Bestückungsdrucke sichtbar.

| Aktion | Wirkung |
|--------|---------|
| Mausrad | Zoom um den Mauszeiger |
| Ziehen | Verschieben; Ziehen an einem Stift oder Niederhalter verschiebt ihn |
| Klick auf ein Pad | Pad auswählen; alle Pads seines Netzes werden umrandet. Hat das Pad eine Prüfnadel, wird auch sie ausgewählt. |
| Doppelklick auf ein Pad | Prüfnadel auf dem Pad hinzufügen oder entfernen. Die Prüfnadel kommt von der betrachteten Seite; ein Pad ohne Kupfer auf dieser Seite bekommt seine Prüfnadel von der anderen Seite. |
| Klick auf die Platine beim Setzen | Ein Teil der auf der Registerkarte [Mechanik](#registerkarte-mechanik) gewählten Art setzen |
| `Entf` | Ausgewählte Prüfnadel oder ausgewähltes Teil entfernen |
| `Esc` | Setzen oder das Wählen eines Verbindungsendes beenden; sonst die Auswahl aufheben |
| Doppelklick neben die Platine, `F` oder die Rahmen-Schaltfläche | Ganze Platine anzeigen |

Steht der Mauszeiger auf einem Pad, werden Referenz, Netz, Typ, Größe und die Prüfnadeln darauf angezeigt, auf einer Bohrung ihr Durchmesser und der Fangstift darin. Prüfnadeln der betrachteten Seite sind gefüllte Kreise mit ihrer Nummer (**P1**, **P2** …); Prüfnadeln von der anderen Seite sind gestrichelt. Fangstifte heißen **T1**, **T2** …, Vorzentrierungsstifte **C1** …, Stützstifte **S1** … und Niederhalter **R1** …. Eine rote Prüfnadel oder ein rotes Teil hat einen Fehler, eine orange eine Warnung (siehe [Prüfungen](#prüfungen)).

## Registerkarte Allgemein

Name, Prüfling, Revision, Ersteller und Notizen des Nadeladapters, wie sie auf dem Aufbaublatt stehen, dazu die Test-Hardware, die Nadeladapter-Datei und die Platinendatei.

**Platinenlagen…** legt fest, was die Zeichnungen des [Aufbaublatts](#aufbaublatt) von der Platine zeigen. Es gibt vier Spalten, eine je Art von Zeichnung: **Montage | oben**, **Montage | unten**, **Verdrahtung | oben** und **Verdrahtung | unten**. Eine in einer Spalte angekreuzte Lage wird dort gezeichnet. Die Pfeile ändern die Reihenfolge (oben in der Liste wird oben gezeichnet), das Farbfeld die Farbe und der Schieberegler die Deckkraft. Lagen der abgewandten Seite der Platine werden gestrichelt gezeichnet, wie durch die Platine hindurch gesehen.

| Schaltfläche | Wirkung |
|--------------|---------|
| **Alle anzeigen** / **Alle ausblenden** | Alle Lagen in allen Spalten umschalten |
| **Standarddarstellung** | Standardfarben und -deckkraft |
| **Standardreihenfolge** | Standard-Zeichenreihenfolge |
| **Als Standard speichern** | Diese Lagen für neue Nadeladapter und für Nadeladapter ohne eigene Auswahl verwenden |
| **Standard laden** | Die als Standard gespeicherten Lagen übernehmen |

Standardmäßig zeigen die Montagezeichnungen Pads, Bohrungen, Bestückungsdruck und Bauteilfläche ihrer Seite, die Verdrahtungszeichnungen Pads, Bohrungen und Bestückungsdruck ihrer Seite.

## Registerkarte Pads

Die Liste aller Pads der Platine, um die zu kontaktierenden Pads zu finden.

| Filter | Wirkung |
|--------|---------|
| Suche | Referenz, Pad (`TP3.1`), Netz oder Footprint, die den Text enthalten. `*` und `?` sind Platzhalter (`TP*`), mehrere Begriffe müssen alle passen (`J1 GND`). Die gefundenen Pads werden auf der Platine hervorgehoben. |
| **Nur Testpunkte** | Pads von Testpunkt-Footprints: Bibliotheksname enthält *TestPoint* oder die Referenz ist `TP` mit einer Zahl. Standardmäßig an, wenn die Platine Testpunkte hat. |
| **Nur mit Netz** | Blendet Pads ohne Netz aus |

Die Spalte **Erreichbar** zeigt, von welcher Seite eine Prüfnadel das Pad berühren kann: Kupfer auf dieser Seite, das nicht von Lötstopplack bedeckt ist. **Prüfnadel von unten** / **Prüfnadel von oben** fügen eine Prüfnadel auf dem ausgewählten Pad hinzu, sofern das Pad auf dieser Seite Kupfer und noch keine Prüfnadel hat; ein Doppelklick auf eine Zeile wirkt wie ein Doppelklick auf der Platine. **Entfernen** nimmt die Prüfnadeln vom ausgewählten Pad, auf beiden Seiten.

**Alle gelisteten von unten** / **Alle gelisteten von oben** setzen auf jedes Pad, das die Liste gerade zeigt, eine Prüfnadel. Zusammen mit den Filtern und einer Suche wie `TP*` sind so alle Testpunkte in einem Schritt bestückt. Es gelten dieselben Regeln: Pads, die schon eine Prüfnadel haben – egal von welcher Seite –, überspringt der Befehl ebenso wie Pads ohne Kupfer auf dieser Seite. Die Statusleiste meldet, wie viele Prüfnadeln dazugekommen sind und wie viele Pads übersprungen wurden.

## Registerkarte Prüfnadeln

Die Prüfnadeln des Nadeladapters mit Pad, Netz, Seite, Nadeltyp und Position. Die Position ist in Millimetern vom **Ursprung** angegeben: dem Bohr-/Bestückungsursprung der Platine, wenn er in KiCad gesetzt ist, sonst der linken unteren Ecke des Platinenumrisses, so wie die Platine im Nadeladapter liegt. X zeigt nach rechts und Y nach oben, **von oben gesehen**, auch für Prüfnadeln von unten.

- **Typ**: der [Nadeltyp](#nadeltypen); neue Prüfnadeln bekommen den **Typ für neue Prüfnadeln**.
- **Bemerkung**: freier Text für das Aufbaublatt, z. B. „langer Hub“.

| Schaltfläche | Wirkung |
|--------------|---------|
| **Neu nummerieren** | Nummeriert die Prüfnadeln nach Seite (oben zuerst), dann zeilenweise von links oben, wie sie auf der Zeichnung zu finden sind. Die Liste ist danach nach den neuen Nummern sortiert. |
| **Entfernen** | Entfernt die ausgewählte Prüfnadel. |

### Nadeltypen

Ein Nadeltyp beschreibt eine bestimmte Prüfnadel (Federkontaktstift) samt Hülse. Die Maße entnehmen Sie dem Datenblatt der verwendeten Prüfnadeln; alle Angaben sind in Millimetern. Die Liste **Typen** unter den Prüfnadeln zeigt die Typen des Nadeladapters mit Name, Hersteller, Teilenummer und Bemerkung. Wählen Sie einen Typ aus, um über der Liste seine Maße zu bearbeiten. Die Skizze neben den Feldern zeigt, wo jedes Maß liegt; ihre Buchstaben stehen auch neben den Feldern.

| Skizze | Feld | Bedeutung |
|--------|------|-----------|
| | **Name** | Z. B. die Baureihe |
| | **Hersteller**, **Teilenummer** | Der Prüfnadel, für die Stückliste |
| | **Hülse Hersteller**, **Hülse Teilenr.** | Der Hülse, die in der Stückliste eine eigene Zeile bekommt |
| A | **Ø Prüfnadel** | Durchmesser der Prüfnadel. Nur zur Information. |
| B | **Bohrung Ø** | Loch für die Hülse in der Kontaktträgerplatte |
| C | **Durchbruch Ø** | Loch in der Andruckplatte, durch das die Prüfnadel kommt; 0 = Bohrungsdurchmesser |
| D | **Höhe** | Wie weit die nicht eingedrückte Prüfnadel aus der Platte zur Platine hin herausragt, für die [Höhen](#höhen) |
| E | **Min. Pad** | Kleinstes Pad, das die Spitze sicher trifft |
| F | **Abstand** | Kleinster Abstand zwischen den Mitten zweier Prüfnadeln einer Platte |
| G | **Freiraum** | Kleinster Abstand von der Mitte der Prüfnadel zur Bauteilfläche eines anderen Bauteils ihrer Seite |
| H | **Hub maximal** | Wie weit sich die Prüfnadel höchstens eindrücken lässt |
| I | **Hub empfohlen** | Wie weit sie im geschlossenen Nadeladapter eingedrückt sein soll: der Arbeitshub aus dem Datenblatt |
| | **Bemerkung** | Freier Text |

| Schaltfläche | Wirkung |
|--------------|---------|
| **Typ hinzufügen** | Ein neuer Typ mit den Werten des ausgewählten |
| **Aus Bibliothek** | Fügt einen Typ aus Ihrer Nadelbibliothek hinzu oder aktualisiert die Kopie im Nadeladapter. Das Papierkorbsymbol neben einem Typ löscht ihn aus der Bibliothek; Nadeladapter, die ihn enthalten, behalten ihre Kopie |
| **In Bibliothek speichern** | Speichert den ausgewählten Typ in Ihrer Nadelbibliothek, für andere Nadeladapter |
| **Für alle Prüfnadeln** | Gibt allen Prüfnadeln den ausgewählten Typ |
| **Entfernen** | Entfernt den Typ; seine Prüfnadeln bekommen den Standardtyp oder, wenn es der letzte Typ war, keinen |

Die Nadeladapter-Datei enthält eine eigene Kopie der Typen; sie ist also für sich vollständig und ändert sich nicht, wenn sich die Bibliothek ändert. Ein neuer Nadeladapter enthält noch keine Typen: Fügen Sie die Typen, die Sie verwenden, mit **Aus Bibliothek** oder **Typ hinzufügen** hinzu. Der erste Typ wird zum **Typ für neue Prüfnadeln**; auch bereits gesetzte Prüfnadeln bekommen ihn. Die Bibliothek enthält anfangs drei Beispiele (100, 75 und 50 mil). Diese Zahlen benennen die Nadelgröße nach ihrem Rastermaß von Mitte zu Mitte, also dem **Abstand** des Typs; sie sind weder der Durchmesser noch der Freiraum. Die Werte der Beispiele sind typisch, stammen aber von keinem bestimmten Hersteller – gleichen Sie sie mit dem Datenblatt Ihrer Prüfnadeln ab. Wenn Sie die Beispiele nicht mehr brauchen, löschen Sie sie aus der Bibliothek.

## Registerkarte Verdrahtung

![ATLab Fixture Designer, Registerkarte Verdrahtung](images/Designer_Wiring_de.png)

In der Liste oben wird jede Prüfnadel mit der Test-Hardware verdrahtet. Eine hier ausgewählte Prüfnadel ist auch auf der Platine und auf der Registerkarte Prüfnadeln ausgewählt.

- **Verbindungen**: alles, womit die Prüfnadel direkt verdrahtet ist, z. B. `c7 · MEAS 7, R1.1`: Pins von J101 mit der Ressource dahinter, Bauteilanschlüsse und andere Prüfnadeln. Eine Prüfnadel kann beliebig viele Verbindungen haben; gewählt werden sie in der [Verbindungsauswahl](#verbindungsauswahl).
- **Bemerkung**: freier Text zu den Verbindungen der Prüfnadel; er steht in der Verdrahtungstabelle des Aufbaublatts.

| Schaltfläche | Wirkung |
|--------------|---------|
| **MEAS-Kanäle zuweisen** | Legt jede Prüfnadel ohne Verbindung auf einen Matrixkanal: Eine Prüfnadel auf einem Netz, das schon direkt oder über einen Draht auf einem MEAS-Kanal liegt, bekommt denselben Kanal, die anderen den nächsten freien Kanal. MEAS 1 bleibt frei, da er meist reserviert ist. |
| **Trennen** | Entfernt alle Verbindungen der ausgewählten Prüfnadel, auch die aus der Liste **Weitere Verbindungen**. |

Mehrere Prüfnadeln auf demselben Netz dürfen sich einen Pin teilen; sie werden einfach parallel verdrahtet.

### Verbindungsauswahl

Auf der Registerkarte Verdrahtung steht neben der Platine alles, womit sich eine Prüfnadel verbinden lässt, als Kacheln: die Pins von J101, nach Ressource gruppiert (MEAS, STIM, I²C …), die Bauteilanschlüsse und die anderen Prüfnadeln. Die oberste Zeile nennt die Prüfnadel oder das Verbindungsende, um das es gerade geht.

1. Wählen Sie eine Prüfnadel in der Liste oder auf der Platine aus.
2. Klicken Sie auf eine Kachel, um die Prüfnadel damit zu verbinden.
3. Danach ist automatisch die nächste Prüfnadel ohne Verbindung ausgewählt. War die Prüfnadel schon verbunden, bleibt sie ausgewählt.

Soll eine Prüfnadel mehrere Verbindungen bekommen, z. B. GND zu fünf Pins, halten Sie beim Anklicken der Kacheln **Strg** gedrückt: Die Prüfnadel bleibt dann ausgewählt. Um eine schon verbundene Prüfnadel zu ergänzen, wählen Sie sie aus und klicken die weiteren Kacheln an. Ein Klick auf eine blaue Kachel entfernt diese Verbindung.

- Belegte Kacheln sind gefüllt, die aktuellen Verbindungen sind blau. Zeigen Sie mit der Maus auf eine Kachel, um Pin, Belegung und Netz zu sehen.
- **Gleiches Netz** bietet die Pins an, auf denen schon andere Prüfnadeln desselben Netzes liegen, oder deren Bauteilanschlüsse, wenn sie keinen Pin haben.
- Die **Suche** findet Pins, Ressourcen, Bauteile, Prüfnadeln und Netze, z. B. `c7`, `meas 7` oder `sda`. **Enter** übernimmt den markierten Treffer, mit **Strg+Enter** bleibt dabei die Prüfnadel ausgewählt.
- **Nur freie** blendet belegte Kacheln aus. Ein Klick auf den Titel einer Gruppe klappt sie zu.

### Bauteile und Verbindungen

Manchmal sitzt zwischen Platine und Test-Hardware noch etwas, z. B. ein Vorwiderstand, ein Relais oder ein Steckverbinder zu einem anderen Gerät. Solche Bauteile werden auf der Registerkarte **Verdrahtung** beschrieben. Sie gehören nur zur Verdrahtung und haben keinen Platz auf einer Platte.

**Bauteile**: **Bauteil hinzufügen** fügt eine Zeile mit dem Bezeichner `?` und den Anschlüssen `1, 2` hinzu. Tragen Sie den Bezeichner (R1, K1, U1 …), eine Beschreibung (z. B. den Wert) und die Anschlüsse ein, mit Komma getrennt. **Hersteller** und **Teilenummer** sind optional und erscheinen in der Stückliste. Anschlüsse können beliebig heißen, z. B. `A1, A2, COM, NC, NO` für ein Relais oder `VIN, VOUT, GND` für ein Modul. Benennen Sie einen Anschluss um, gehen seine Drähte mit. Entfernen Sie einen, bleiben seine Drähte an ihm hängen, und die [Prüfungen](#prüfungen) melden sie.

**Weitere Verbindungen**: alle Drähte, die nicht schon als Verbindung einer Prüfnadel angelegt sind, z. B. von einem Bauteil zu einem Pin. Jedes Ende ist ein Pin von J101, ein Bauteilanschluss oder eine Prüfnadel. **Verbindung hinzufügen** legt eine neue Verbindung an; ihre beiden Enden wählen Sie nacheinander in der Verbindungsauswahl. Um ein Ende zu ändern, klicken Sie es in der Liste an und danach die neue Kachel; **Esc** bricht ab. Beispiele:

| Von | Nach | Bedeutung |
|-----|------|-----------|
| R1.2 | c7 | Vorwiderstand auf MEAS 7; sein anderer Anschluss R1.1 ist eine Verbindung der Prüfnadel P3 |
| R1.2 | K1.COM | Vorwiderstand auf einen Relaiskontakt |

Ein Bauteil verbindet seine Anschlüsse **nicht** miteinander. Im Beispiel liegt c7 deshalb nicht auf dem Netz von P3: Der Pin bekommt kein Netz der Platine, ATLab zeigt für ihn kein Netz an, und die Kurzschlussprüfung sieht nicht durch R1 hindurch. Ein Netz wird nur über Drähte weitergegeben: über die Verbindungen der Prüfnadeln, auch untereinander, und über die übrigen Verbindungen.

## Registerkarte Test-Hardware

Die Pins von J101 führen zu diesen Ressourcen des Test Interface Adapters (siehe [Registerkarte Test-Hardware](04-test-hardware.md)):

| Ressource | Pins | Verwendung |
|-----------|------|------------|
| **MEAS 1 … 32** | c1 … c32 | Matrixkanäle. Jeder lässt sich in einem Testschritt auf die H- oder L-Seite des Messbusses schalten, ein Kanal pro Netz genügt also. |
| **STIM 1 … 16 In / Out** | b1 … b32 | Die beiden Kontakte eines Stimulationsrelais |
| **EXT STIM 1 … 4 H / L** | a3 … a10 | Ausgänge der externen Stimulationsrelais (Eingänge am Schnittstellenstecker) |
| **SENSE H / L** | a1, a2 | Sense-Leitungen des Messbusses |
| **PROG 1 … 10** | a11 … a20 | 1:1 zum Programmierstecker durchgeführt |
| **RS485**, **I²C**, **UART** | a21 … a32 | Isolierte Schnittstellen mit Signalen, VREF und GND |

Die Registerkarte listet jeden Pin mit Ressource, Signal, Netz und dem, was mit ihm verbunden ist (Prüfnadeln, Bauteilanschlüsse, andere Pins), und zeigt, wie viele Pins und Matrixkanäle belegt sind.

## Registerkarte Mechanik

Neben den Prüfnadeln braucht ein Nadeladapter Stifte, die die Platine ausrichten und halten:

| Teil | Platte | Zweck |
|------|--------|-------|
| **Fangstift** (T) | Andruckplatte | Steht in einer Bohrung der Platine, durchkontaktiert oder nicht, und richtet sie genau aus |
| **Vorzentrierungsstift** (C) | Andruckplatte | Steht neben der Platinenkante und zentriert die Platine grob beim Einlegen |
| **Stützstift** (S) | Andruckplatte | Die Platine liegt auf ihm auf, damit sie sich unter den Prüfnadeln nicht durchbiegt |
| **Niederhalter** (R) | Niederhalterplatte | Drückt die Platine auf die Prüfnadeln |

Die Schaltfläche einer Art (**Fangstift**, **Vorzentrierungsstift**, **Stützstift**, **Niederhalter**) anklicken und auf die Platine klicken, um ein Teil zu setzen; jeder Klick setzt ein weiteres, bis `Esc` gedrückt oder die Schaltfläche erneut angeklickt wird. Während des Setzens legt **Typ zum Setzen** neben den Schaltflächen fest, welchen Typ der nächste Klick setzt; für jede Art bleibt die letzte Auswahl erhalten, bis ein anderer Nadeladapter geöffnet wird. Der Typ eines gesetzten Teils lässt sich in der Liste ändern. Ein Teil wird durch Ziehen verschoben oder durch Eingabe von **X** und **Y** in der Liste.

- Ein **Fangstift** gehört in eine Bohrung: auf oder neben eine Bohrung der Platine klicken, der Stift springt hinein. Beim Ziehen springt er in die nächste Bohrung oder, wenn keine in der Nähe ist, zurück in seine.
- Ein **Vorzentrierungsstift** springt neben die Platinenkante, mit dem **Kantenabstand** seines Typs, damit die Platine frei hineinfällt.
- **Stützstifte** und **Niederhalter** bleiben, wo sie gesetzt werden.

Die Platinendatei enthält keine Bauteilhöhen. Haben Ihre Niederhalter einen dickeren Schaft, tragen Sie unter **Höchstes Bauteil** ein, wie hoch das höchste Bauteil auf der Seite ist, auf die sie drücken. Damit können die Prüfungen feststellen, ob der Schaft über die Bauteile passt: Die **Länge dünnes Ende** des Niederhalters muss größer sein. Prüfen Sie den Wert, wenn Sie **Platine kopfüber** ändern, denn dann drücken die Niederhalter auf die andere Seite.

### Teiletypen

Die Liste **Typen** unter den Teilen funktioniert wie die Nadeltypen: **Typ hinzufügen**, **Aus Bibliothek**, **In Bibliothek speichern** und **Entfernen**. Jeder Typ hat eine **Art**; ein Teil kann nur einen Typ seiner Art bekommen. Auch Teiletypen enthält ein neuer Nadeladapter noch nicht; Teile, die Sie vorher setzen, bekommen den ersten Typ ihrer Art, den Sie hinzufügen. Ändern Sie die Art eines Typs, bekommen seine Teile einen anderen Typ ihrer Art oder keinen, wenn es keinen gibt. Alle Maße sind in Millimetern angegeben.

Name, Art, Hersteller, Teilenummer und Bemerkung werden in der Liste festgelegt. Alles Weitere bearbeiten Sie über der Liste, sobald ein Typ ausgewählt ist; dort erscheinen nur die Felder, die für ihn gelten. Die Skizze neben den Feldern passt sich jeder Änderung an und zeigt, wo jedes Maß liegt. Ihre Buchstaben stehen auch neben den Feldern.

| Skizze | Feld | Gilt für | Bedeutung |
|--------|------|----------|-----------|
| | **Name** | Alle | Z. B. die Größe |
| | **Hersteller**, **Teilenummer** | Alle | Für die Stückliste |
| | **Art** | Alle | Fangstift, Vorzentrierungsstift, Stützstift oder Niederhalter |
| A | **Ø an der Platine** | Alle | Durchmesser, wo das Teil die Platine berührt |
| B | **Ø Schaft** | Niederhalter | Dickerer Schaft hinter dem dünnen Ende, damit nur der Teil nahe der Platine dünn ist; 0 = kein Schaft |
| B | **Ø Schulter** | Fangstifte | Schulter, auf der die Platine aufliegt; 0 = keine Schulter |
| E | **Länge dünnes Ende** | Niederhalter mit Schaft | Von der Spitze bis zum Schaft |
| E | **Stiftlänge über der Schulter** | Fangstifte mit Schulter | Von der Spitze bis zur Schulter |
| F | **Fase am Absatz, Breite** | Niederhalter mit Schaft | Fase in der Ecke zwischen dünnem Ende und Schaft, quer zum Niederhalter gemessen. Sie ist Pflicht, denn an einer scharfen Ecke bricht ein gedruckter Niederhalter. |
| J | **Fase am Absatz, Länge** | Niederhalter mit Schaft | Dieselbe Fase in Längsrichtung; 0 = so lang wie breit (45°) |
| D | **Höhe** | Alle | Gesamthöhe aus der Platte zur Platine hin |
| C | **Bohrung Ø** | Alle | Loch für das Teil in seiner Platte. Kann bei einem Typ für den 3D-Druck 0 bleiben. |
| | **Durchbruch Ø** | Niederhalter | Loch in der Kontaktträgerplatte oben, durch das der Niederhalter ragt; 0 = Bohrungsdurchmesser |
| H | **Kantenabstand** | Vorzentrierungsstifte | Spalt zwischen Stift und Platinenkante |
| | **Freiraum** | Alle | Kleinster Abstand von seinem Rand zu einem Bauteil seiner Seite |
| | **Spitze** | Alle | **Flach**, **Angefast** oder **Gerundet** (eine Halbkugel) |
| G | **Fase an der Spitze, Breite** | Angefaste Spitzen | Fase quer zum Stift gemessen |
| K | **Fase an der Spitze, Länge** | Angefaste Spitzen | Dieselbe Fase in Längsrichtung; 0 = so lang wie breit (45°) |
| | **Bemerkung** | Alle | Freier Text |
| | **In 3D-Druck aufnehmen** | Alle | Der [Export für den 3D-Druck](#export-für-den-3d-druck) formt das Teil fest an seine Platte an |

Die Schulter eines Fangstifts hat keine Fase, damit die Platine plan aufliegen kann. Auf einem solchen Stift liegt die Platine in der Höhe **Höhe** minus **Stiftlänge über der Schulter**, auf einem Stützstift in seiner **Höhe**.

Schaft, Schulter, Absatz und Spitze bestimmen die Form des Teils im 3D-Druck-Export und fließen in die Prüfungen ein. Die übrigen Fertigungsdateien brauchen nur den Bohrungsdurchmesser.

## Prüfungen

Die Prüfungen laufen nach jeder Änderung. Die Registerkarte **Prüfungen** listet die Ergebnisse, die Statusleiste zeigt die Zahl der Fehler und Warnungen; ein Klick auf ein Ergebnis wählt seine Prüfnadel oder sein Teil aus.

| Schwere | Prüfung |
|---------|---------|
| Fehler | **Kurzschluss:** Die Verdrahtung verbindet Prüfnadeln auf verschiedenen Netzen, über einen Pin oder über Verbindungen. |
| Fehler | Ein Bauteil hat **keinen Bezeichner**, oder zwei Bauteile haben **denselben Bezeichner**. |
| Fehler | Eine Verbindung führt zu einem **Anschluss, den das Bauteil nicht hat** (z. B. nach Ändern der Anschlüsse). |
| Fehler | Das Pad hat auf der Seite der Prüfnadel **kein Kupfer** oder ist dort **mit Lötstopplack bedeckt**. |
| Fehler | Das Pad **gibt es nicht mehr** auf der Platine, z. B. nach einer Platinenänderung. |
| Fehler | Zwei Prüfnadeln auf **demselben Pad** von derselben Seite. |
| Fehler | Zwei Prüfnadeln einer Platte stehen **enger** als der Abstand ihrer Nadeltypen. |
| Fehler | Ein Fangstift steht **in keiner Bohrung** oder **passt nicht** hinein. |
| Fehler | Die Schulter eines Fangstifts ist **nicht breiter als die Bohrung der Platine**. Die Platine kann also nicht aufliegen. |
| Fehler | Der Durchbruch einer Prüfnadel in der Andruckplatte **überschneidet die Bohrung eines Fangstifts**. |
| Fehler | Ein Vorzentrierungsstift **überdeckt die Platine**. |
| Fehler | Ein Stützstift oder Niederhalter steht **nicht unter der Platine** oder **berührt ein Bauteil**. |
| Fehler | Ein Nadeltyp hat **keinen Bohrungsdurchmesser**. |
| Fehler | Der Typ eines Teils hat **keinen Bohrungsdurchmesser**, sofern er nicht für den 3D-Druck markiert ist. |
| Fehler | Eine **Platte lässt sich nicht fertigen**: Bohrungen überschneiden sich, eine Bohrung liegt zu nah am Plattenrand oder an einem Ausschnitt oder über dem Rand einer Tasche. Das Ergebnis nennt die Platte. |
| Fehler | Die **Form eines Teiletyps ist nicht möglich**: Schaft oder Schulter sind nicht breiter als das Teil an der Platine, das dünne Ende ist nicht kürzer als die Höhe, die Fase am Absatz fehlt oder ist zu groß, oder die Spitze passt nicht. |
| Fehler | Ein für den 3D-Druck markierter Typ hat **keinen Durchmesser oder keine Höhe**. |
| Fehler | Ein Niederhalter mit einem für den 3D-Druck markierten Typ hat **keinen Durchbruch** in der Kontaktträgerplatte oben. |
| Warnung | Eine Prüfnadel ist **nicht verdrahtet**: Sie hat keine Verbindung. |
| Warnung | Ein Bauteil oder einige seiner **Anschlüsse sind nicht verdrahtet**, oder es hat keine Anschlüsse. |
| Warnung | Eine Verbindung hat **nicht beide Enden** oder führt zu ihrem Anfang zurück. |
| Warnung | Eine Prüfnadel oder ein Teil hat **keinen Typ**. |
| Warnung | Das Pad ist **kleiner** als das minimale Pad des Nadeltyps. |
| Warnung | Eine Prüfnadel liegt **auf oder nahe einem anderen Bauteil** ihrer Seite: näher an seiner Bauteilfläche als der Freiraum des Nadeltyps. Der Footprint des kontaktierten Pads selbst zählt nicht. |
| Warnung | Ein Teil liegt **näher an einem Bauteil** als der Freiraum seines Typs. |
| Warnung | Der **Schaft** eines Niederhalters ragt über ein Bauteil, und **Höchstes Bauteil** ist nicht eingetragen oder nicht kleiner als die Länge des dünnen Endes. |
| Warnung | Die **Schulter** eines Fangstifts ragt in ein Bauteil hinein, sodass die Platine womöglich nicht plan aufliegt. |
| Warnung | Eine **Platte lässt sich nicht für den 3D-Druck fertigen**, z. B. weil ein gedrucktes Teil in einer Tasche steht. Die normalen Plattendateien sind davon nicht betroffen. |
| Warnung | Der Durchbruch eines Niederhalters in der Kontaktträgerplatte oben ist **enger als sein Schaft**, nur das dünne Ende passt hindurch. |
| Warnung | Die Platine **läge schief**: Die Schultern der Fangstifte und die Stützstifte tragen sie in unterschiedlicher Höhe. Das wird nur geprüft, wenn ein Fangstift eine Schulter hat. |
| Warnung | Ein Vorzentrierungsstift steht nicht im **Kantenabstand** seines Typs zur Platinenkante. |
| Warnung | Das Pad hat **kein Netz**. |
| Warnung | Ein Netz liegt auf **mehreren MEAS-Kanälen**. |
| Warnung | Eine **Schnittstelle** ist nur teilweise verdrahtet: Eine isolierte Schnittstelle braucht alle ihre Leitungen vom Prüfling, auch VREF und GND. |
| Warnung | Bei einer **externen Stimulation** ist nur die H- oder nur die L-Leitung verdrahtet. |
| Warnung | **Netz** oder **Position** eines Pads haben sich geändert, seit der Nadeladapter gespeichert oder die Prüfnadel gesetzt wurde. |
| Fehler | Geschlossen hat eine Prüfnadel **keinen Kontakt** oder wird weiter als ihr **maximaler Hub** eingedrückt. |
| Fehler | Die Andruckplatte ist offen **nicht weiter** von der unteren Kontaktträgerplatte entfernt als geschlossen, oder geschlossen bleibt **kein Platz für die Platine**. |
| Warnung | Geschlossen wird eine Prüfnadel um über 20 % mehr oder weniger als ihr **empfohlener Hub** eingedrückt, oder der empfohlene Hub eines Typs ist größer als sein maximaler. |
| Fehler | Ein Niederhalter **stößt** beim Schließen **auf einen Vorzentrierungs- oder Fangstift**: Beide überschneiden sich von oben gesehen, und der Stift ragt über die Platine hinaus. Der Schaft eines Niederhalters stößt nur auf Stifte, die mindestens so weit über die Platine hinausragen, wie das dünne Ende lang ist. |
| Warnung | Eine Prüfnadel von unten **berührt die Platine schon im offenen Zustand**. |
| Warnung | Ein Niederhalter ist für den Abstand zwischen Niederhalterplatte und Platine um mehr als 0,1 mm **zu kurz oder zu lang**. |
| Warnung | Ein Niederhalter und ein Vorzentrierungs- oder Fangstift **überschneiden sich von oben gesehen**, aber die Höhe des Stifts oder der Platine ist nicht bekannt. |
| Warnung | Ein Vorzentrierungs- oder Fangstift ist **zu hoch** für den Abstand zwischen der Andruckplatte und der Platte darüber. |
| Warnung | Das **höchste Bauteil** einer Seite hat zwischen der Platine und der Platte auf dieser Seite keinen Platz. |
| Hinweis | Die **Höhen** sind nicht vollständig geprüft, weil Angaben fehlen. Der Hinweis nennt sie. |
| Hinweis | Bei einem **Stimulationskanal** ist nur einer seiner Kontakte verdrahtet: Der andere muss im Nadeladapter verdrahtet werden, z. B. mit einer Versorgung. |
| Hinweis | Die Platinendatei hat sich seit dem Speichern des Nadeladapters geändert. |

## Registerkarte Fertigung

### Platten

Ein Nadeladapter besteht aus mehreren Platten. Von unten nach oben:

| Platte | Inhalt |
|--------|--------|
| **Kontaktträgerplatte unten** | Die Hülsen der Prüfnadeln von unten |
| **Andruckplatte** | Auf ihr liegt die Platine. Bohrungen für Fang-, Vorzentrierungs- und Stützstifte und Durchbrüche, durch die die Prüfnadeln von unten kommen. |
| **Kontaktträgerplatte oben** | Die Hülsen der Prüfnadeln von oben und Durchbrüche, durch die die Niederhalter kommen. Nur mit Prüfnadeln von oben nötig. |
| **Niederhalterplatte** | Die Niederhalter, und die Hülsen der Prüfnadeln von oben, wenn beide in einer Platte sitzen |

Die Liste zeigt jede Platte mit Größe und Inhalt (Nadelbohrungen, Durchbrüche, Stift- und Niederhalterbohrungen, Rahmenbohrungen, Ausschnitte, Taschen). Die **Dicke** jeder Platte wird für die STEP-Dateien und die [Höhen](#höhen) eingegeben. **Teilenummer** und **Bemerkung** (z. B. das Material) sind optional und erscheinen in der Stückliste. Durchbrüche, die sich überschneiden oder weniger als 0,2 mm Material zwischen sich lassen, werden zu einem Durchbruch zusammengefasst; die Liste zeigt, wie viele.

**Platine kopfüber** gilt für eine Platine, die mit der Oberseite nach unten im Nadeladapter liegt. Dann kommen die Prüfnadeln der Oberseite in die Kontaktträgerplatte unten, die Stifte berühren die Oberseite und die Niederhalter die Unterseite.

**Drehung der Platine** dreht die Platine im Nadeladapter, von oben gesehen gegen den Uhrzeigersinn. Möglich ist jeder Winkel, die Schaltflächen drehen um jeweils 90°, so wie es die aktuelle Ansicht zeigt. Prüfnadeln, Stifte und Niederhalter drehen sich mit. Platten mit fester Größe oder einem Umriss aus einer DXF- oder SVG-Datei behalten ihre Ausrichtung, **Platinenumriss + Rand** umschließt die gedrehte Platine, und ein Umriss auf einer Platinenlage dreht sich mit. Die Koordinaten in den Listen und in den Plattendateien gelten für die gedrehte Platine. Texte auf der Platine drehen sich mit. Mit **Texte lesbar ausrichten** werden diejenigen umgedreht, die sonst auf dem Kopf stehen würden.

**Prüfnadeln oben und Niederhalter in einer Platte** gilt für einen Nadeladapter, dessen Niederhalterplatte auch die Prüfnadeln von oben trägt. Er hat dann keine Kontaktträgerplatte oben und keine Durchbrüche für die Niederhalter; die Prüfnadeln von oben bekommen ihre Hülsen in der Niederhalterplatte, und die Verdrahtungszeichnung des Aufbaublatts zeigt die Niederhalterplatte. Ohne Prüfnadeln von oben macht die Einstellung keinen Unterschied.

Probleme, die die Fertigung einer Platte verhindern, stehen auf der Registerkarte [Prüfungen](#prüfungen). Solange sie bestehen, werden die Plattendateien nicht geschrieben.

### Höhen

Von den Höhen hängt ab, ob die Prüfnadeln Kontakt haben: Geschlossen muss der Nadeladapter sie richtig weit eindrücken, und offen dürfen sie die Platine noch nicht berühren, damit sie sich zuerst auf die Fangstifte setzen lässt. Tragen Sie die Abstände zwischen den zugewandten Seiten der Platten in Millimetern ein:

| Zwischen | Offen | Geschlossen |
|----------|-------|-------------|
| **Kontaktträgerplatte unten – Andruckplatte** | ✓ | ✓ |
| **Andruckplatte – Kontaktträgerplatte oben** | | Mit Kontaktträgerplatte oben |
| **Kontaktträgerplatte oben – Niederhalterplatte** | | Mit Kontaktträgerplatte oben |
| **Andruckplatte – Niederhalterplatte** | | Ohne Kontaktträgerplatte oben |

Für die Platten über der Platine gibt es keinen offenen Abstand, denn sie werden beim Öffnen abgehoben. Ein leeres Feld bedeutet, dass der Abstand nicht bekannt ist; 0 ist ein gültiger Abstand.

Alles andere ergibt sich aus Angaben, die es schon gibt:

- die **Dicke** der Platten und die Dicke der Platine aus der KiCad-Datei,
- die Höhe, in der die **Platine** über der Andruckplatte **aufliegt**: die Höhe der Stützstifte oder der Schultern der Fangstifte. Mindestens ein solcher Stift muss gesetzt sein.
- **Höhe**, **Hub maximal** und **Hub empfohlen** der [Nadeltypen](#nadeltypen) sowie die **Höhe** der Niederhalter, Vorzentrierungs- und Fangstifte.

**Höchstes Bauteil zur Andruckplatte hin** ist optional. Damit können die Prüfungen feststellen, ob die Bauteile dieser Seite zwischen Platine und Andruckplatte Platz haben.

Die Seitenansicht zeigt Platten, Platine, einen Niederhalter und je Nadeltyp eine Prüfnadel (bis zu drei von jeder Seite), offen und geschlossen. Die Höhen sind maßstäblich, die Breiten nicht. Darunter stehen die Auflagehöhe der Platine und der Hub jedes Nadeltyps. Die [Prüfungen](#prüfungen) melden, was nicht passt; ein Hinweis nennt, was noch fehlt. Ausschnitte und Taschen der Platten werden dabei nicht berücksichtigt.

### Umriss

Alle Platten haben denselben Umriss, sofern bei einer Platte nicht **Eigener Umriss** angekreuzt ist. Gibt es eigene Umrisse, wählt **Umriss bearbeiten von**, welcher Umriss mit den Einstellungen darunter bearbeitet wird: der gemeinsame oder der einer bestimmten Platte.

| Plattenumriss | Bedeutung |
|---------------|-----------|
| **Platinenumriss + Rand** | Der Platinenumriss, vergrößert um den **Plattenrand** |
| **Feste Größe** | Ein Rechteck aus **Breite** × **Höhe** |
| **DXF-Datei** / **SVG-Datei** | Der Umriss aus einer Zeichnung, z. B. des Adaptergehäuses. **Auswählen…** wählt die Datei, die Aktualisieren-Schaltfläche liest sie erneut. |
| **Platinenlage** | Der Umriss, der in KiCad auf einer Lage der Platine gezeichnet ist, z. B. `User.1`, `Dwgs.User` oder `Margin` |

Eine feste Größe und ein Umriss aus einer Datei oder Lage werden auf der Platine zentriert; mit **Versatz X** / **Versatz Y** lassen sie sich verschieben.

Aus einer Zeichnung wird so gelesen:

- Linien dürfen sich an ihren Enden beliebig treffen, auch drei oder mehr in einem Punkt. Doppelt gezeichnete Linien zählen einmal.
- Der äußere Rand der Zeichnung wird der Plattenumriss.
- Jede geschlossene Fläche darin wird eine **Form**: runde werden **Rahmenbohrungen** (z. B. für die Schrauben der Platte), die übrigen **Ausschnitte**. Eine Form darf Kanten mit dem Umriss teilen – etwa eine zum Plattenrand offene Tasche, deren Öffnung durch die Randlinie geschlossen ist – und in einer anderen Form liegen.
- Linien, die zu keiner Form im Umriss gehören (offene Linien, Formen außerhalb), bleiben erhalten und werden auf einer eigenen Lage exportiert.
- Bögen bleiben Bögen.

Linien, die sich zwischen ihren Enden kreuzen, werden nicht geteilt; die Statuszeile weist darauf hin. Teilen Sie sie im CAD-Programm am Kreuzungspunkt.

DXF-Dateien dürfen Linien, Bögen, Kreise, Polylinien, Ellipsen und Splines enthalten. Die Einheit wird aus der Datei gelesen; gibt sie keine an, gelten Millimeter. SVG-Dateien dürfen Pfade und alle Grundformen enthalten. Unter den Einstellungen zeigt eine Zeile die Größe der Platte und die Anzahl der Kreise und Ausschnitte – oder was nicht verwendet werden konnte.

Die äußerste geschlossene Linie ist der Plattenumriss, bei einer runden Platte also der Kreis um alles andere. Formen darin werden nur dann zu runden Bohrungen, wenn sie wirklich Kreise sind, alle anderen zu Ausschnitten. Splines und Ellipsen werden mit kurzen geraden Stücken nachgebildet.

#### Formen und Taschen

Alle Formen eines importierten Umrisses stehen unter **Formen**. Normalerweise wird eine Form durch die Platte gefräst. Für eine Form, die nur bis zu einer bestimmten **Tiefe** gefräst wird, setzen Sie den Haken bei **Tasche** und wählen die Seite, von der aus gefräst wird: Die **Platinenseite** zeigt zur Platine, die **abgewandte Seite** von ihr weg. In der Platinenansicht sind Taschen schattiert; ein Klick auf eine Form in der Liste hebt sie dort hervor.

Die Tiefe gehört zum Umriss: Platten mit gemeinsamem Umriss haben auch dieselben Taschen. Ist eine Tasche mindestens so tief wie die Platte dick, geht sie durch diese Platte hindurch. Beim erneuten Einlesen der Datei behalten unveränderte Formen ihre Tiefe. Taschen gibt es nur bei einem Umriss aus einer DXF- oder SVG-Datei.

## Export

**Exportieren…** (`Strg+E`) in der oberen Leiste schreibt die Fertigungsdateien in einen Ordner. Kreuzen Sie die gewünschten Platten an und wählen Sie das **Format**. Das Format bleibt auch beim nächsten Start erhalten.

| Format | Inhalt |
|--------|--------|
| **Zeichnung (DXF)** | DXF R12 für CAM und CAD, in Millimetern. Nur was gefertigt wird: der Plattenumriss als eine geschlossene Polylinie, die Bohrungen als Kreise auf einer Lage je Art (`PLATE_OUTLINE`, `PROBE_HOLES`, `PROBE_OPENINGS`, `TOOLING_PIN_HOLES`, `PRE_CENTERING_PINS`, `SUPPORT_PINS`, `PUSH_RODS`, `PUSH_ROD_OPENINGS`, `FRAME_HOLES`, `CUTOUTS`), damit jede ihr Werkzeug bekommt. Taschen liegen auf `POCKETS`, ihre Tiefe wird im CAM festgelegt. Linien einer importierten Zeichnung, die zu keiner Form gehören, liegen auf `OTHER_GEOMETRY`. |
| **Zeichnung (SVG)** | Dasselbe als SVG, z. B. für Laserschneider und Inkscape: eine Gruppe (Inkscape-Ebene) je Art, Haarlinien ohne Füllung |
| **3D-Modell (STEP)** | Die Platte als Volumenkörper mit Dicke, Bohrungen, Ausschnitten und Taschen, die Seite zur Platine bei Z = 0 |
| **3D-Druck (STEP)** | Die Platte als Volumenkörper mit den daran angeformten markierten Teilen, siehe [Export für den 3D-Druck](#export-für-den-3d-druck) |

Die Dateien heißen `<Nadeladapter> - <Platte>`, z. B. `Netzteil - Andruckplatte.dxf`. Jede Datei zeigt ihre Platte **von der Seite zur Platine gesehen**: die Platten unter der Platine von oben, die Platten über der Platine von unten, also links-rechts gespiegelt. Die Koordinaten sind in Millimetern vom Bohr-/Bestückungsursprung der Platine oder, wenn sie keinen hat, von ihrer linken unteren Ecke. Solange eine Platte Probleme hat, werden die Dateien nicht geschrieben; die Meldung nennt sie. Vorhandene Dateien werden erst nach Rückfrage ersetzt.

### Export für den 3D-Druck

Das Format **3D-Druck (STEP)** schreibt für jede angekreuzte Platte eine STEP-Datei. Teile, deren Typ mit **In 3D-Druck aufnehmen** markiert ist, sind darin fest an die Platte angeformt, beide bilden also einen einzigen Körper. Statt einer Bohrung steht ein solches Teil auf der Seite seiner Platte, die zur Platine zeigt, und zwar mit Schaft oder Schulter, Fase am Absatz und Spitze.

- Prüfnadeln, Durchbrüche und Teile, deren Typ nicht markiert ist, behalten ihre Bohrungen.
- Die Dateien heißen `<Nadeladapter> - <Platte> (3D-Druck).step`.
- Mindestens ein gesetztes Teil muss einen für den 3D-Druck markierten Typ haben.
- Die Teile werden genau mit den eingegebenen Maßen modelliert. Die Toleranzen Ihres Druckers zu berücksichtigen und druckbare Durchmesser zu wählen, liegt bei Ihnen.

## Wenn sich die Platine ändert

Der Nadeladapter bezieht sich auf Pads über Footprint-Referenz und Padnummer (z. B. `TP12.1`), eine geänderte Platine behält die Prüfnadeln also auf ihren Pads.

- **Platine neu laden** (`F5`) liest die Platinendatei erneut, z. B. nach einer Änderung in KiCad. Die Filter der Registerkarte Pads bleiben, wie sie sind.
- **Platine wechseln…** verwendet eine andere Platinendatei, z. B. eine neue Revision des Prüflings.

Positionen und Netze kommen immer aus der aktuellen Platinendatei. Die Prüfungen vergleichen sie mit dem Stand beim letzten Speichern des Nadeladapters und melden jede Prüfnadel, deren Pad verschoben wurde, ein anderes Netz hat oder nicht mehr existiert.

## Aufbaublatt

**Aufbaublatt (PDF)…** (`Strg+P`) erstellt ein PDF (A4 quer) in der Reihenfolge der Arbeit:

1. **Angaben** zu Nadeladapter und Platine, unter anderem die Lage der Platine (kopfüber, gedreht).
2. **Stückliste**: jeder Nadeltyp mit seiner Hülse in einer eigenen Zeile, jeder Teiletyp, die Platten mit Größe, Dicke, Teilenummer und Bemerkung sowie die Bauteile der Verdrahtung, wobei gleiche Bauteile in einer Zeile stehen. Bei Prüfnadeln, Teilen und Bauteilen stehen Anzahl, Hersteller und Teilenummer dabei.
3. **Montage**, einmal für jede Platte, in die Prüfnadeln oder Teile kommen:
   - **Prüfnadeln**: Anzahl, Bohrungsdurchmesser, Überstand über der Platte und Nummern der Prüfnadeln je Typ sowie die Bemerkungen einzelner Prüfnadeln,
   - **Stifte** oder **Niederhalter**: Anzahl, Bohrungsdurchmesser, Überstand über der Platte und Namen je Typ,
   - die **Montagezeichnung**: die Platte mit Umriss und Durchbrüchen sowie ihre Prüfnadeln und Teile. Zu sehen ist die Seite zur Platine, von der Hülsen, Stifte und Niederhalter eingesetzt werden: die Platten unter der Platine von oben, die Platten über der Platine von unten. Von der Platine ist die Seite gezeichnet, die der Platte zugewandt ist.

   Kurze Tabellen stehen auf derselben Seite wie die Zeichnung, lange auf einer Seite davor.

   Jeder Nadeltyp hat in der Zeichnung eine eigene Markerform: Kreis, Quadrat, Raute und Sechseck, danach dieselben Formen hohl. Das reicht für acht Typen je Platte; ab dem neunten Typ wiederholen sich die Formen. Die Teile haben dieselben Symbole wie in der Platinenansicht, mit ihrem Namen darüber. Jede Platte hat ihre eigene Farbe, die eine Legende erklärt.
4. **Verdrahtung**: jede herzustellende Verbindung mit beiden Enden und Bemerkung. Hat der Nadeladapter Prüfnadeln auf beiden Seiten, sind die Verbindungen nach Platten aufgeteilt; solche ohne Prüfnadel oder zwischen zwei Platten stehen unter **Weitere Verbindungen**. Jede Verbindung hat eine Nummer: Die Verbindungen der [Registerkarte Verdrahtung](#registerkarte-verdrahtung) behalten ihren dortigen Namen (W1, W2 …), die Verbindungen der Prüfnadeln (nach Platte und Pin sortiert) sind danach fortlaufend nummeriert. Darunter stehen die **nicht verdrahteten** Prüfnadeln, damit keine vergessen wird. Danach folgt für jede Kontaktträgerplatte eine **Verdrahtungszeichnung**, von der Außenseite gesehen, an der die Drähte angeschlossen werden; nicht verdrahtete Prüfnadeln sind hohl gezeichnet.

In den Zeichnungen steht jede Prüfnadelnummer in ihrem Marker, sodass sich Nummern nie überlappen. Wo Prüfnadeln so eng stehen, dass ihre Nummern zu klein zum Lesen wären, lässt die Zeichnung sie weg und umrahmt den Bereich; jeder umrahmte Bereich folgt vergrößert auf einer eigenen Seite (**Detail A**, **Detail B** …).

Prüfnadeln, Teileliste und Verdrahtung haben Kästchen zum Abhaken beim Bau. Welche Platinenlagen die Zeichnungen zeigen, wird auf der [Registerkarte Allgemein](#registerkarte-allgemein) festgelegt. Haben die Prüfungen Fehler gefunden, fragt der Fixture Designer vor dem Erstellen nach.

## Nadeladapter-Datei

Ein Nadeladapter wird als `.atlabfix`-Datei gespeichert (`Strg+S`, **Speichern unter…** `Strg+Umschalt+S`): einfaches JSON wie die Projektdateien von ATLab, gut geeignet für Versionsverwaltung. Sie enthält:

- die Angaben zum Nadeladapter und die Test-Hardware,
- den Pfad der Platinendatei (relativ zur Nadeladapter-Datei, wenn beide auf demselben Laufwerk liegen) und ihre Prüfsumme,
- die Nadeltypen und Teiletypen,
- jede Prüfnadel mit Nummer, Pad, Seite, Nadeltyp, Verbindungen, Bemerkung und Verdrahtungsbemerkung sowie dem Netz und der Position, die das Pad beim Speichern hatte,
- die Bauteile der Verdrahtung und die zusätzlichen Verbindungen,
- jedes Teil mit Art, Typ und Position,
- die Plattenumrisse (mit einer Kopie importierter Zeichnungen, damit der Nadeladapter vollständig bleibt, wenn die Zeichnung verschoben wird), Dicke, Teilenummer und Bemerkung der Platten, die Abstände zwischen den Platten und die Lage der Platine,
- die Lagen der Zeichnungen im Aufbaublatt.

Wird die Platinendatei beim Öffnen eines Nadeladapters nicht gefunden, fragt der Fixture Designer nach ihrem neuen Ort. Beim Schließen oder Öffnen eines anderen Nadeladapters mit ungespeicherten Änderungen fragt er, ob sie gespeichert werden sollen.

## Den Nadeladapter in ATLab verwenden

In ATLab übernimmt **Nadeladapter importieren…** im Bereich [Platine und Netze](06-configuration.md#platine-und-netze) die Platine, das Netz auf jedem verdrahteten Pin der Test-Hardware und die Positionen der Prüfnadeln eines Nadeladapters. Ein Pin, der nur über ein Bauteil des Nadeladapters mit der Platine verbunden ist, bekommt kein Netz. Die [Platinenansicht](14-running-tests.md#platinenansicht) der Registerkarte Testausführung zeigt dann für jeden Schritt, wo er mit der Platine verbunden ist, einschließlich der Prüfnadeln. Auf Wunsch werden die Netze auch zu den Kanalbezeichnungen des Projekts.

## Sprache, Design, Farben und Info

Sprache (Deutsch, Englisch) und helles oder dunkles Design werden in der Werkzeugleiste umgeschaltet und gemerkt. Beim ersten Start übernimmt der Fixture Designer Sprache und Design von ATLab. Die Palettenschaltfläche legt die Farben der Prüfnadeln, Fang-, Vorzentrierungs- und Stützstifte, Niederhalter und der Umrisse von Kontaktträgerplatten, Andruckplatte und Niederhalterplatte fest. Sie gelten für die Platinenansicht und die Zeichnungen des Aufbaublatts und werden gemerkt; **Standardfarben** stellt sie wieder her. Die Plattendateien (DXF, SVG) sind immer schwarz. Die Schaltfläche ⓘ zeigt Version, Build und Systeminformationen.
