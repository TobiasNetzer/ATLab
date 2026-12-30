# 14. Tests ausführen

Tests werden auf der Registerkarte **Testausführung** gestartet. Bediener arbeiten normalerweise mit ausgeschaltetem Entwicklungsmodus und sehen nur Werkzeugleiste, Schrittliste und Ergebnisleiste.

![Einen Test ausführen](images/Testing_Tab_de.png)

## Steuerung der Ausführung

| Schaltfläche | Kürzel | Aktion |
|--------------|--------|--------|
| **Einzelschritt ausführen** | `F3` | Führt nur den ausgewählten Schritt aus (siehe unten). |
| **Testausführung des ausgewählten Moduls starten** | `F4` | Führt nur die Schritte des ausgewählten Moduls aus, auch wenn das Modul deaktiviert ist. |
| **Testausführung ab ausgewähltem Schritt starten** | `Umschalt+F4` | Führt das Modul des ausgewählten Schritts ab diesem Schritt aus. Der Lauf endet mit dem letzten Schritt des Moduls, auch wenn das Modul deaktiviert ist. |
| **Dauertest starten** | `Strg+F5` | Führt die ganze Sequenz in einer Endlosschleife aus, bis sie gestoppt wird oder ein Ausführungsfehler auftritt. |
| **Testausführung starten** (▶) | `F5` | Führt die ganze Sequenz einmal aus. |
| **Testausführung fortsetzen** | `Enter` | Während eines Laufs sichtbar. Beendet einen sich wiederholenden Schritt (Aktion *Wiederholen*) und fährt mit dem nächsten Schritt fort. |
| **Testausführung stoppen** (■) | `Esc` | Bricht den laufenden Test ab. |

Während ein Test läuft, sind Bearbeitungs- und Projektbefehle gesperrt, und Modul- und Schrittliste folgen dem aktuellen Schritt. *Testausführung starten* und *Dauertest starten* führen nur aktivierte Module aus.

### Wie ein Testschritt ausgeführt wird

Jeder Schritt durchläuft dieselben Phasen:

1. **Kommentardialog (optional)** – ist *Kommentar anzeigen* aktiv, wird der Kommentar angezeigt und der Bediener muss **Weiter** klicken.
2. **Werte auflösen** – Grenzwerte, Sollwert und Verzögerung werden berechnet, einschließlich `{Variable}`-Verweisen.
3. **Relais schalten** – Matrix-, Stimulations- und externe Stimulationsrelais werden gemäß Schritt eingestellt.
4. **Warten** – die Verzögerung des Schritts läuft ab (bei mehr als einer Sekunde mit Fortschrittsbalken).
5. **Erfassen** – die Auswertungsquelle liefert einen Rohwert; die Antwortverarbeitung kann daraus eine Zahl extrahieren.
6. **Bewerten** – der Wert wird mit Unter- und Obergrenze verglichen; die Abweichung vom Sollwert wird berechnet.
7. **Entscheiden** – die Bestanden- oder Fehlgeschlagen-Aktion legt fest, wie es weitergeht (fortfahren, wiederholen, springen, beenden oder Kommentar anzeigen).

Vor dem ersten und nach dem letzten Schritt werden alle Relais zurückgesetzt.

### Unterschiede zwischen den Startarten

| | Test starten | Dauertest | Ab Auswahl | Modul | Einzelschritt |
|---|:---:|:---:|:---:|:---:|:---:|
| Fragt Seriennummer ab (falls aktiv) | ✔ | ✔ (einmal) | – | – | – |
| Automatischer Ergebnisexport (falls aktiv) | ✔ | ✔ (jeder Lauf) | – | – | – |
| Setzt Relais vorher und nachher zurück | ✔ | ✔ | ✔ | ✔ | – |
| Befolgt Bestanden-/Fehlgeschlagen-Aktionen | ✔ | ✔ | ✔ | ✔ | – |
| Zeigt *Kommentar anzeigen*-Dialog vor dem Schritt | ✔ | ✔ | ✔ | ✔ | – |
| Aktualisiert die Laufzähler | ✔ | ✔ | – | – | – |

**Testausführung des ausgewählten Moduls starten** und **Testausführung ab ausgewähltem Schritt starten** sind für die Entwicklung einzelner Module gedacht. Ein *Springe zu* auf einen Schritt außerhalb des Moduls beendet den Lauf mit einem Fehler.

**Einzelschritt ausführen** ist für die Entwicklung gedacht: Es schaltet die Relais und Boundary-Scan-Pins des Schritts, wartet, erfasst und bewertet den Wert und zeigt das Ergebnis – sonst nichts. Die Relais **bleiben danach im Zustand des Schritts**. Verwenden Sie es zum Abstimmen von Masken, Grenzwerten und Verzögerungen. Ignorierte Schritte werden nicht ausgeführt. Auch die Boundary-Scan-Pins werden weiter getrieben, bis der nächste Einzelschritt oder **Stopp** (`Esc`) sie freigibt (siehe [Boundary Scan während der Testausführung](12-boundary-scan.md#boundary-scan-während-der-testausführung)).

## Eingabe der Seriennummer

Ist **Seriennummer abfragen** in den Projekteinstellungen aktiv, erscheint beim Klick auf *Testausführung starten* oder *Dauertest starten* der Dialog **Seriennummer eingeben**. Ein Barcodescanner im Tastaturmodus kann verwendet werden.

- **Starten** beginnt den Test. Die Schaltfläche ist nur aktiv, wenn die Eingabe nicht leer ist und – bei aktivierter Validierung – die Validierungsregeln erfüllt.
- **Abbrechen** bricht den Start ab.

Die Seriennummer erscheint im Feld **Seriennummer** der Ergebnisleiste, in den Dateinamen exportierter Ergebnisse und im PDF-Bericht.

## Bedienerdialoge

Während eines Laufs kann ATLab Dialoge anzeigen:

| Dialog | Titel | Schaltflächen | Wirkung |
|--------|-------|---------------|---------|
| Kommentar anzeigen (vor dem Schritt) | *Benutzerinformation* | **Weiter** / **Abbrechen** | Abbrechen stoppt den Test. |
| Aktion *Kommentar anzeigen* | *Benutzerinformation* | **Weiter** / **Abbrechen** | Zeigt optional den Messwert. Abbrechen stoppt den Test. |
| Schritt mit Benutzerbestätigung | *Warten auf Benutzerbestätigung* | **Bestanden** / **Fehlgeschlagen** | Ergebnis `1` oder `0`. |
| Schritt mit Benutzereingabe | *Warten auf Benutzereingabe* | **Weiter** / **Abbrechen** | Die eingegebene Zahl ist das Ergebnis. Abbrechen stoppt den Test. |

Dialoge können ein Bild enthalten. Wird ein Dialog ohne Wahl einer Schaltfläche geschlossen, zählt das als **Abbrechen** (bzw. **Fehlgeschlagen** bei einer Benutzerbestätigung).

## Die Ergebnisleiste

Unterhalb der Schrittliste:

| Element | Beschreibung |
|---------|--------------|
| Statusbanner | **Test läuft** mit Fortschrittsbalken, danach **Test bestanden** (grün), **Test fehlgeschlagen** (rot), **Test abgebrochen** oder **Testausführung fehlgeschlagen**. |
| **Testdauer** | Verstrichene Zeit des Laufs. |
| **Fehlgeschlagene Schritte** | Anzahl fehlgeschlagener Schritte in diesem Lauf. Rot hervorgehoben, wenn größer als null. |
| **Fehlgeschlagene Schritte (alle Durchläufe)** | Nur sichtbar, nachdem ein Dauertest gestartet wurde: fehlgeschlagene Schritte aller Durchläufe dieses Dauertests. Wird beim nächsten Dauertest zurückgesetzt und ausgeblendet, sobald eine andere Art von Lauf startet. Rot hervorgehoben, wenn größer als null. |
| **Bestandene Tests** | Bestandene Läufe / alle Läufe seit dem Öffnen des Projekts, mit Prozentangabe. Gezählt werden nur *Testausführung starten* und *Dauertest starten*. Nützlich bei Dauertests. |
| **Bediener** | Benutzername des Betriebssystems; erscheint auch im Bericht als *Bediener*. |
| **Prüfling (DUT)** | Gerätename, Revision, Variante und Teilenummer aus der [Registerkarte Dokumentation](13-documentation-tab.md#prüfling-dut), oder `-`. Beim Darüberfahren werden die einzelnen Felder angezeigt. |
| **Seriennummer** | Seriennummer des aktuellen Laufs oder `-`. Beim Darüberfahren wird eine lange Seriennummer vollständig angezeigt. |

Bei schmalem Fenster werden *Prüfling (DUT)* und *Seriennummer* mit „…“ gekürzt.

### Gesamtergebnis

| Status | Wann |
|--------|------|
| **Test bestanden** | Der Lauf wurde beendet und kein Schritt ist fehlgeschlagen. |
| **Test fehlgeschlagen** | Der Lauf wurde beendet und mindestens ein Schritt ist fehlgeschlagen (einschließlich Timeouts und Überläufen). |
| **Test abgebrochen** | Der Lauf wurde vom Bediener gestoppt (Stopp-Schaltfläche, `Esc`, Steuermodul oder *Abbrechen* in einem Dialog). |
| **Testausführung fehlgeschlagen** | Ein Schritt konnte gar nicht ausgeführt werden (z. B. Gerät nicht erreichbar, Antwort nicht lesbar). Der Lauf wird abgebrochen. |

Ergebnisse werden nur bei **bestandenen** und **fehlgeschlagenen** Läufen exportiert.

## Zwischen fehlgeschlagenen Schritten springen

Nach einem Lauf springen zwei Schaltflächen rechts neben der Ausführungssteuerung zwischen den fehlgeschlagenen Schritten:

| Schaltfläche | Kürzel | Funktion |
|--------------|--------|----------|
| **Zum vorherigen fehlgeschlagenen Testschritt springen** (Umriss-Pfeil nach oben mit Strich) | `Umschalt+F8` | Wählt den nächstgelegenen fehlgeschlagenen Schritt vor dem ausgewählten Schritt aus. |
| **Zum nächsten fehlgeschlagenen Testschritt springen** (Umriss-Pfeil nach unten mit Strich) | `F8` | Wählt den nächstgelegenen fehlgeschlagenen Schritt nach dem ausgewählten Schritt aus. Ist kein Schritt ausgewählt, wird der erste fehlgeschlagene Schritt ausgewählt. |

Die Suche läuft über alle Module in ihrer Reihenfolge und wechselt in der Modulliste zum Modul des gefundenen Schritts. Eine Schaltfläche ist nur aktiv, wenn es in ihrer Richtung einen fehlgeschlagenen Schritt gibt; ist kein ausgeführter Schritt fehlgeschlagen, sind beide gesperrt. Während ein Test läuft, sind beide gesperrt. Sie stehen auch bei ausgeschaltetem Entwicklungsmodus zur Verfügung.

## Messfenster

Die Lupen-Schaltfläche (**Messfenster anzeigen**) blendet zwischen Schrittliste und Ergebnisleiste eine große Anzeige ein. Sie zeigt Untergrenze, Messwert und Obergrenze des ausgewählten Schritts auf einer Skala – aus der Entfernung lesbar und praktisch, um mit einem sich wiederholenden Schritt ein Potentiometer abzugleichen.

## Platinenansicht

Die Platinen-Schaltfläche (**Platinenansicht anzeigen**) in der Werkzeugleiste blendet unter der Schrittliste die KiCad-Platine des Prüflings ein (wie im Bild am Anfang dieses Kapitels). Sie zeigt, **wo der ausgewählte Schritt die Platine kontaktiert**, und steht auch Bedienern zur Verfügung. Voraussetzung sind eine Platine im Projekt und die Netze an den Pins der Test-Hardware (siehe [Platine und Netze](06-configuration.md#platine-und-netze)).

Für den ausgewählten Schritt hebt die Ansicht ganze Netze hervor – Pads, Leiterbahnen und Durchkontaktierungen – jeweils in der Farbe ihrer Rolle. Der Rest der Platine wird abgedunkelt. Die Standardfarben:

| Farbe | Rolle |
|-------|-------|
| Rot | **H**-Seite des Messbusses (Matrixkanal von Matrix H) |
| Blau | **L**-Seite des Messbusses (Matrixkanal von Matrix L) |
| Grün | Geschlossene Stimulationsrelais (ihr In- und Out-Pin) |
| Orange | Geschaltete externe Stimuli (H und L) |
| Lila | Schnittstelle eines Schritts **Schnittstellenbefehl** (Leitungen von I²C, UART oder RS485, einschließlich VREF und GND) |
| Cyan | Pins aus dem Bereich **Boundary Scan** und eines Schritts **Boundary-Scan-Bus** am umrandeten Baustein; die geprüften Netze eines Schritts **Boundary-Scan-Verbindungstest** |

Über der Platine gibt es für jede Rolle eine Schaltfläche (**MEAS H**, **MEAS L**, **STIM**, **EXT STIM**, **Schnittstelle**, **Boundary Scan**, **Fehlgeschlagen**). Ein Klick auf den Namen blendet die Rolle aus – auf der Platine, in der Legende und in der Abdeckung. Ein Klick auf den farbigen Punkt ändert die Farbe, entweder aus der Palette oder als `#RRGGBB`; **Standard** stellt die ursprüngliche Farbe wieder her. Dieselben Farben gelten für die Platinenbilder im PDF-Bericht.

Darunter nennt die Legende jede Verbindung mit Ressource der Test-Hardware und Netz, z. B. `H MEAS 4 +3V3`; *kein Netz zugeordnet* kennzeichnet einen Kanal ohne Netz, *nicht auf der Platine* ein Netz, das es auf der Platine nicht gibt, etwa weil es in KiCad umbenannt wurde. Flächen (Zonen, Kupferflächen) werden standardmäßig nicht hervorgehoben, da z. B. eine GND-Fläche den Großteil der Platine bedecken würde. Mit **Flächen** werden sie schwach gefüllt angezeigt. Prüfnadeln aus einem importierten Nadeladapter erscheinen auf ihren Pads.

**Während eines Tests** folgt die Ansicht dem laufenden Schritt. **Fehlgeschlagene** Schritte bleiben markiert: Ihre Netze werden rot gestrichelt umrandet, bis der nächste Lauf beginnt oder ein anderes Projekt geöffnet wird. Nach dem Lauf sieht man auf der Platine also, wo die Fehler liegen. Der Titel eines fehlgeschlagenen Schritts erscheint rot.

| Bedienelement | Wirkung |
|---------------|---------|
| **Oben / Unten** | Platine von oben oder von unten gesehen (gespiegelt, so wie die Nadelplatte sie sieht) |
| **Flächen** | Auch die Flächen der Netze hervorheben. Standardmäßig aus; die Einstellung wird gemerkt und gilt auch für die Platinenbilder im PDF-Bericht. |
| **Abdeckung** | Statt des ausgewählten Schritts alle Netze zeigen, die die Schritte des Projekts erreichen, mit ihrer Anzahl. Ignorierte Schritte zählen nicht mit. |
| Rahmen-Schaltfläche | Ganze Platine anzeigen (auch mit `F` oder einem Doppelklick neben die Platine) |
| Lagen-Schaltfläche | Angezeigte KiCad-Lagen: Kupfer, Bestückungsdruck, Fertigung, Bauteilfläche, Benutzerlagen, Pads oben, Pads unten und Bohrungen. Ein Klick auf das Farbfeld einer Lage ändert ihre Farbe; **Standardfarben** stellt die Farben von KiCad wieder her. |
| Mausrad / Ziehen | Zoomen / verschieben |
| Klick auf ein Pad | Pad auswählen; alle Pads seines Netzes werden umrandet |

Mit dem Trenner zwischen Schrittliste und Platine lässt sich die Aufteilung der Höhe ändern. Schrittliste, Platine und Modulliste haben dabei jeweils eine Mindestgröße. Sichtbarkeit, Höhe, Seite, Flächen, angezeigte Rollen, Farben und Lagen werden für den Benutzer gemerkt.

Hat sich die Platinendatei seit der Zuordnung der Netze geändert, weist die Ansicht darauf hin. Im Entwicklungsmodus macht **Netze geprüft** die aktuelle Datei zur neuen Referenz.

## Oszilloskop-Ansicht

Ist ein [Oszilloskop](09-evaluation-sources.md#oszilloskop)-Schritt ausgewählt, erscheint unter der Schrittliste die Oszilloskop-Ansicht. Ist zugleich die Platinenansicht eingeblendet, teilen sich beide den Platz nebeneinander; mit dem Trenner dazwischen verändern Sie die Breiten.

Die Ansicht zeigt die aufgenommene Kurve des Schritts mit Zeit- und Spannungsachse. Der Titel nennt den Schritt, rot bei einem Fehlschlag; daneben stehen die Messung und ihr Ergebnis. Die Pegel, mit denen die Messung rechnet (etwa oberer und unterer Pegel, 10 % und 90 % bei der Anstiegszeit), sind gestrichelt eingezeichnet. Bei einer Hüllkurve erscheinen das Band grün, die Referenzkurve gestrichelt und die Punkte außerhalb des Bands rot. Eine gepunktete senkrechte Linie markiert den Triggerpunkt. Schritte, die die vorherige Aufnahme auswerten, zeigen diese Aufnahme.

Solange der Schritt noch nicht gelaufen ist, zeigt die Ansicht ein leeres Diagramm mit dem Bildschirmausschnitt, den der Schritt am Oszilloskop einstellt: zehn Teilungen Zeit um die Horizontalposition und acht Teilungen Spannung um den Offset. Änderungen im Schritteditor übernimmt es sofort.

| Bedienung | Wirkung |
|-----------|---------|
| Mausrad | Zeitachse an der Mausposition zoomen |
| `Strg` + Mausrad | Spannungsachse zoomen |
| Ziehen mit der linken Maustaste | Auf das aufgezogene Rechteck zoomen; ein flaches oder schmales Rechteck zoomt nur die Zeit- bzw. Spannungsachse |
| Ziehen mit der rechten oder mittleren Maustaste | Verschieben |
| Doppelklick / Rahmen-Schaltfläche | Ganze Kurve anzeigen |
| Farbpunkt | Farbe der Kurve wählen. Sie wird für den Benutzer gespeichert, getrennt für das helle und das dunkle Design. |
| Mauszeiger | Senkrechte Linie mit Zeit und Spannung an der Mausposition |
| **Einlernen** | Nur im Entwicklungsmodus und bei einer Hüllkurve: Die angezeigte Kurve wird zur Referenzkurve des Schritts |

Die Kurve bleibt erhalten, bis der Schritt erneut läuft oder der nächste Test beginnt; mit dem Projekt wird sie nicht gespeichert.

## Debuggen

Bei eingeschaltetem Debug-Modus hält ein Lauf an Haltepunkten an und – wenn **Bei Fehler anhalten** aktiv ist – nach einem fehlgeschlagenen Schritt. Solange er wartet, bleiben Relais, Boundary-Scan-Pins und Messgeräte, wie sie sind – Sie können also direkt an der Platine nachmessen. In der Ergebnisleiste steht dann **Angehalten** bzw. **Nach Fehler angehalten**.

Die Debug-Schaltflächen liegen rechts neben denen für fehlgeschlagene Schritte:

| Schaltfläche | Kürzel | Funktion |
|--------------|--------|----------|
| **Debug-Modus aktivieren** (Käfer-Symbol) | `F9` | Schaltet Haltepunkte und „Bei Fehler anhalten“ scharf. |
| **Bei Fehler anhalten** (Achteck mit Pausezeichen) | | Der Lauf hält **nach einem fehlgeschlagenen Schritt** an, bevor er endet oder springt. Nur bei eingeschaltetem Debug-Modus verfügbar. |
| **Bis zum nächsten Haltepunkt fortsetzen** (Dreieck mit Balken) | `F5` | Setzt den angehaltenen Lauf bis zur nächsten Pause fort. |
| **Einzelschritt weiterschalten** (gebogener Pfeil mit Punkt) | `F10` | Führt den Schritt aus, an dem der Lauf wartet, und hält vor dem nächsten erneut an. |

Beide Schalter lassen sich auch während eines Laufs umlegen: Schalten Sie den Debug-Modus aus und drücken Sie `F5`, läuft der Rest ohne Pause durch. Mit `Esc` stoppen Sie den Lauf jederzeit. Außerhalb des Entwicklungsmodus hält kein Lauf an.

Um eine Sequenz von Anfang an Schritt für Schritt durchzugehen, setzen Sie einen Haltepunkt auf den ersten Schritt und machen mit `F10` weiter.

### Haltepunkte

Ein Haltepunkt hält den Lauf vor seinem Schritt an. Sie setzen ihn über **Haltepunkt ein/aus** im Kontextmenü der Schrittliste oder mit `Strg+B`; die Schrittnummer bekommt dann einen roten Punkt, der bei ausgeschaltetem Debug-Modus blass erscheint. Sind mehrere Schritte ausgewählt, erhalten alle einen Haltepunkt – oder verlieren ihn, wenn schon alle einen hatten. **Alle Haltepunkte entfernen** löscht sie in allen Modulen.

Haltepunkte gelten nur für die laufende Sitzung und werden nicht im Projekt gespeichert.

### Bei Fehler anhalten

Maßgeblich ist das endgültige Ergebnis des Schritts: Ein durch die Fail-Action invertiertes Ergebnis gilt nicht als Fehler, und ein wiederholter Schritt hält erst nach seinem letzten Versuch an. Auch Ausführungsfehler halten den Lauf an. Zeigt die Fail-Action einen Kommentardialog, erscheint dieser zuerst.

Mit `F5` oder `F10` geht es so weiter, wie die Fail-Action es vorsieht – der Lauf endet also z. B. und gibt die Hardware frei. Nach einem Ausführungsfehler endet der Lauf in jedem Fall.

## Steuermodul

Das Steuermodul ist ein USB-HID-Gerät mit zwei beleuchteten Tasten. Aktivieren Sie es in den Projekteinstellungen (**Steuermodul aktivieren**).

| Situation | Linke (grüne) Taste | Rechte (rote) Taste |
|-----------|---------------------|---------------------|
| Ruhezustand | Test starten (wie `F5`) | Test stoppen |
| Während eines sich wiederholenden Schritts | Fortsetzen (wie `Enter`) | Test stoppen |
| Seriennummer-Dialog | Starten (bei gültiger Eingabe) | Abbrechen |
| Benutzerbestätigung-Dialog | **Bestanden** | **Fehlgeschlagen** |
| Benutzereingabe-Dialog | **Weiter** | **Abbrechen** |
| Kommentar-Dialog | **Weiter** | **Abbrechen** |

Die Status-LEDs des Moduls zeigen den Testzustand: Ruhe, läuft, bestanden, fehlgeschlagen und abgebrochen. Wird das Modul beim Aktivieren der Einstellung nicht gefunden, wird die Meldung *„No control module connected.“* protokolliert.

## Einen Test sicher beenden

Wenn ein Test endet – regulär, durch Fehler oder durch Stoppen –, versetzt ATLab alle Boundary-Scan-Bausteine in den Normalbetrieb, setzt alle Relais des Test Interface Adapters zurück und schließt die Verbindungen zu den Messgeräten. Bei **Einzelschritt ausführen** bleiben die Relais so, wie der Schritt sie gesetzt hat; führen Sie einen vollständigen Test aus oder einen Schritt ohne Relais, um sie zurückzusetzen.
