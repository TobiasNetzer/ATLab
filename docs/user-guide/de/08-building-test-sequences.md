# 8. Prüfsequenzen erstellen

Prüfsequenzen werden auf der Registerkarte **Testausführung** mit aktiviertem **Entwicklungsmodus** erstellt (Schraubenschlüssel-Schaltfläche am rechten Ende der Werkzeugleiste). Im Entwicklungsmodus erscheinen rechts neben der Schrittliste die Konfigurationsbereiche.

![Registerkarte Testausführung im Entwicklungsmodus](images/Testing_Tab_de.png)

## Module

Ein Projekt ist in **Module** gegliedert, z. B. *Spannungsversorgung*, *Programmierung* oder *LED-Test*. Jedes Modul hat eine eigene Liste von Testschritten. Der Bereich **Module** links neben der Schrittliste zeigt alle Module des Projekts; ein Klick auf ein Modul zeigt dessen Schritte.

| Element | Bedeutung |
|---------|-----------|
| Kontrollkästchen | Bezieht das Modul in die Testausführung ein. Deaktivierte Module werden abgeblendet dargestellt und vollständig übersprungen. |
| Ladesymbol / ✔ / ✘ | Ein drehendes Symbol, während das Modul ausgeführt wird, sonst das Ergebnis des Moduls nach einem Durchlauf (✘, wenn ein ausgeführter Schritt fehlgeschlagen ist). |

Im Entwicklungsmodus bietet der Bereich Schaltflächen zum **Hinzufügen**, **Entfernen**, **Nach oben / unten verschieben** und **Duplizieren** von Modulen sowie Felder für **Name** und **Beschreibung** des ausgewählten Moduls (die Beschreibung erscheint als Tooltip in der Liste). Ein Projekt enthält immer mindestens ein Modul. Module können nur im Entwicklungsmodus aktiviert oder deaktiviert werden.

Module werden in der Reihenfolge der Liste ausgeführt; die Schritte aller aktivierten Module bilden eine durchgehende Sequenz. Die Schrittnummerierung beginnt in jedem Modul bei 1.

Um Schritte in ein anderes Modul zu verschieben, schneiden Sie sie aus, wählen das Zielmodul und fügen sie ein.

## Die Schrittliste

| Spalte | Inhalt |
|--------|--------|
| **Nr.** | Schrittnummer. Der farbige Streifen links zeigt die *Akzentfarbe* des Schritts. |
| **Name** | Name des Schritts. |
| **Untergrenze / Sollwert / Obergrenze** | Grenzwerte, formatiert mit Einheit und SI-Präfix (z. B. `10,8V`, `1,3mA`). |
| **Messwert** | Ergebnis des letzten Laufs; grün bei bestanden, rot bei fehlgeschlagen. Kann auch `Timeout`, `NACK`, `No signal`, `Pin mismatch` oder `Overflow` zeigen. Manche Schritte haben [Ergebnisdetails](#ergebnisdetails), z. B. die abweichenden Pins oder ein I²C-NACK. |
| **Abweichung** | Abweichung vom Sollwert in Prozent. |
| **Ergebnis** | ✔ oder ✘, nachdem der Schritt ausgeführt wurde. Ein ⓘ daneben kennzeichnet einen Schritt mit Ergebnisdetails. |

Ignorierte Schritte werden abgeblendet dargestellt. Spaltenbreite und -reihenfolge sind veränderbar; sortieren lässt sich die Liste nicht. Passen die Spalten nicht in die Breite, z. B. auf kleinen Bildschirmen, lässt sich die Liste horizontal scrollen. Während eines Tests ist die Bearbeitung gesperrt.

### Ergebnisdetails

Manche Schritte melden mehr als ihren Messwert: die abweichenden Pins einer Boundary-Scan-Prüfung, ein I²C-NACK, eine fehlgeschlagene Antwortprüfung eines Skripts, die Fehler eines Verbindungstests oder den Wert vor einer [Umrechnung](#ausdruck-anwenden). Ein solcher Schritt zeigt ein ⓘ in der Spalte **Ergebnis**.

Ein **Doppelklick** auf den Schritt öffnet den Dialog **Ergebnisdetails**. Er listet alle Meldungen aus der letzten Ausführung des Schritts. Der Text lässt sich markieren; **Kopieren** legt ihn vollständig in die Zwischenablage. Im Entwicklungsmodus öffnet der Kontextmenüeintrag **Ergebnisdetails anzeigen** denselben Dialog. Während eines Tests lässt sich der Dialog nicht öffnen.

Die Details werden außerdem ins Ereignisprotokoll und in die [Testergebnisse](15-results-and-reports.md) geschrieben. Ist der Wert vor einer Umrechnung das einzige Detail, erscheint er nicht im Ereignisprotokoll.

### Mehrere Schritte auswählen

Mit `Strg`+Klick und `Umschalt`+Klick wählen Sie mehrere Schritte aus. Der Konfigurationsbereich zeigt den zuletzt angeklickten Schritt. **Jede Änderung dort wird auf alle ausgewählten Schritte übertragen** – ein schneller Weg, dieselbe Einheit, Verzögerung, dasselbe Gerät oder denselben Relaiszustand für einen ganzen Block von Schritten einzustellen.

Übertragen wird nur das geänderte Feld. Wenn Sie zum Beispiel ein Relais aktivieren, schaltet jeder ausgewählte Schritt dieses Relais ein; seine übrigen Relais bleiben, wie sie sind.

## Bearbeitungsbefehle

| Werkzeugleiste | Kontextmenü | Kürzel | Aktion |
|----------------|-------------|--------|--------|
| **Neuen Testschritt hinzufügen** (`+`) | Hinzufügen | `Einfg` | Fügt einen neuen Schritt nach der Auswahl (oder am Ende) ein. |
| **Ausgewählte Testschritte entfernen** (`−`) | Entfernen | `Entf` | Löscht die ausgewählten Schritte. |
| **Ausgewählten Testschritt nach oben / unten verschieben** (↑ / ↓) | Nach oben / Nach unten | | Verschiebt den ausgewählten Schritt innerhalb seines Moduls um eine Position. Gesperrt, wenn der Schritt bereits der erste (nach oben) oder letzte (nach unten) ist. |
| **Ausgewählte Testschritte duplizieren** | Duplizieren | `Strg+D` | Fügt Kopien direkt nach der Auswahl ein. |
| **Ausgewählte Testschritte ausschneiden** | Ausschneiden | `Strg+X` | Entfernt die Schritte und hält sie zum Einfügen bereit. |
| **Ausgewählte Testschritte kopieren** | Kopieren | `Strg+C` | Kopiert die Schritte. |
| **Testschritte einfügen** | Einfügen | `Strg+V` | Fügt die kopierten/ausgeschnittenen Schritte nach der Auswahl ein. |
| | Haltepunkt ein/aus | `Strg+B` | Setzt oder entfernt einen [Haltepunkt](14-running-tests.md#haltepunkte) an den ausgewählten Schritten. |
| | Alle Haltepunkte entfernen | | Entfernt die Haltepunkte in allen Modulen. |
| | Ergebnisdetails anzeigen | Doppelklick | Zeigt die [Ergebnisdetails](#ergebnisdetails) des ausgewählten Schritts. |

Schritte werden innerhalb ihres Moduls automatisch neu nummeriert. Kopien erhalten neue interne IDs; *Springe zu*-Ziele in kopierten Schritten zeigen daher weiterhin auf die Originalschritte. Wird ein ganzes Modul dupliziert, werden Sprünge zwischen Schritten innerhalb dieses Moduls auf die kopierten Schritte umgelenkt.

---

## Testschritt-Konfiguration

Der obere Bereich rechts bearbeitet die Grundeigenschaften des ausgewählten Schritts. Ist kein Schritt ausgewählt, z. B. in einem leeren Modul, sind alle Bereiche gesperrt und zeigen Standardwerte. Bereiche lassen sich über den Pfeil in ihrer Kopfzeile einklappen; ATLab merkt sich, welche geöffnet sind.

### Name, Grenzwerte und Einheit

| Feld | Beschreibung |
|------|--------------|
| **Name** | Freitext, erscheint in der Liste und in Berichten. |
| **Untergrenze** | Kleinster Wert, der besteht. |
| **Sollwert** | Erwarteter Wert; Grundlage der Abweichung. |
| **Obergrenze** | Größter Wert, der besteht. |
| **Einheit** | Einheitenzeichen wie `V`, `A`, `Ohm`, `Hz`. Wird für die Anzeige und beim Einlesen eingegebener Werte verwendet. |

Ein Schritt **besteht**, wenn `Untergrenze ≤ Messwert ≤ Obergrenze`. Messwert und Grenzwerte werden mit 15 signifikanten Stellen verglichen, sodass winzige Gleitkomma-Ungenauigkeiten (z. B. `0.1 + 0.2` ergibt `0.30000000000000004`) einen Wert, der genau auf einem Grenzwert liegt, nicht durchfallen lassen. Die **Abweichung** beträgt `(Messwert − Sollwert) / Sollwert × 100 %`; ist der Sollwert 0, gibt es keine Abweichung und das Feld bleibt leer.

**Werte eingeben**

- SI-Präfixe werden verstanden: `p` (10⁻¹²), `n` (10⁻⁹), `u` oder `µ` (10⁻⁶), `m` (10⁻³), `k` (10³), `M` (10⁶), `G` (10⁹). Beispiele mit Einheit `V`: `3.3`, `3,3V`, `500mV`, `0.5`.
- Ein SI-Präfix hat Vorrang vor einer falsch geschriebenen Einheit: Bei der Einheit `N` bedeutet `5n` 5 nN, bei der Einheit `K` bedeutet `5k` 5000 K.
- Sowohl `.` als auch `,` werden als Dezimaltrennzeichen akzeptiert.
- Ist eine Eingabe keine Zahl, springt das Feld auf den vorherigen Wert zurück. Ein leeres Feld zählt als `0`.
- Wenn Sie einen **Sollwert** eingeben, werden Unter- und Obergrenze aus der **Standardtoleranz** des Projekts neu berechnet, auch wenn dort vorher eine Variable stand (z. B. Sollwert `12` bei 10 % → `10.8` … `13.2`). Geben Sie zuerst den Sollwert ein und passen Sie danach die Grenzwerte an.
- Eine feste Untergrenze kann nicht größer als der Sollwert sein, eine feste Obergrenze nicht kleiner; ATLab korrigiert solche Eingaben.
- Um auf einen exakten Wert zu prüfen, setzen Sie alle drei auf dieselbe Zahl (z. B. `1` für eine Benutzerbestätigung oder eine Übereinstimmung).

**Anzeige von Einheiten**

Werte werden mit automatischem SI-Präfix angezeigt (`0.0013 A` → `1,3mA`). Setzen Sie die Einheit in geschweifte Klammern, z. B. `{°C}` oder `{rpm}`, wird die Präfixskalierung abgeschaltet und der Wert ohne Präfix mit dem Einheitentext angezeigt.

**Variablen in Grenzwerten**

Grenzwerte, Sollwert und Verzögerung können Laufzeitvariablen enthalten, z. B. `{V_Ref}` oder einen Ausdruck wie `{expr:{V_Ref}*1.05}`. Sie werden bei jeder Ausführung des Schritts aufgelöst. Die automatische Toleranzberechnung entfällt, sobald einer der drei Werte eine Variable enthält. Siehe [Kapitel 10](10-commands-variables-expressions.md).

### Verzögerung

Wartezeit zwischen dem Schalten der Relais (und dem Setzen der [Boundary-Scan-Pins](#boundary-scan-pins)) und dem Erfassen des Werts, zum Einschwingen. Der Wert ist in **Sekunden**, sofern kein Präfix angegeben wird: `0.5`, `500ms`, `2`, `2s`. Verzögerungen über einer Sekunde zeigen einen Fortschrittsbalken mit *Warten...*.

### Auswertung

Wählt die [Auswertungsquelle](09-evaluation-sources.md): **Keine**, **Multimeter**, **Oszilloskop**, **Skript**, **Gerätebefehl**, **Schnittstellenbefehl**, **Externes Programm**, **Benutzerbestätigung**, **Benutzereingabe**, **Ausdruck**, **Datei**, **Boundary-Scan-Bus** oder **Boundary-Scan-Verbindungstest**. Darunter erscheint der passende Editorbereich.

### Kommentar

Text für den Bediener. Er wird in einem Dialog angezeigt, wenn *Kommentar anzeigen* aktiv ist, wenn die Bestanden-/Fehlgeschlagen-Aktion *Kommentar anzeigen* ist, und als Frage bei *Benutzerbestätigung*- und *Benutzereingabe*-Schritten. Der Kommentar darf `{Variable}`-Verweise enthalten, die durch den aktuellen Wert ersetzt werden.

---

## Erweiterte Einstellungen

Zum Aufklappen auf **Erweiterte Einstellungen** klicken.

| Einstellung | Beschreibung |
|-------------|--------------|
| **Schritt ignorieren** | Der Schritt wird bei der Ausführung übersprungen und nicht exportiert. Nützlich zum vorübergehenden Deaktivieren. |
| **Vom Export ausschließen** | Der Schritt läuft und zählt für das Gesamtergebnis, wird aber nicht in CSV, PDF, JSON oder die Datenbank geschrieben (z. B. Einrichtungsschritte). |
| **Akzentfarbe** | Farbe des Streifens neben der Schrittnummer. Zum optischen Gruppieren von Schritten. |
| **Kommentar anzeigen** | Vor der Ausführung des Schritts wird der Kommentar in einem Dialog mit **Weiter** / **Abbrechen** angezeigt. Abbrechen bricht den Test ab. Über die Bild-Schaltfläche daneben (**Bild zu Meldungsfenster hinzufügen**) fügen Sie dem Dialog ein Bild hinzu (PNG, JPG, BMP, GIF, WEBP) – z. B. ein Foto, wo eine Prüfspitze anzusetzen ist. Bei *Benutzerbestätigung*- und *Benutzereingabe*-Schritten ist das Kontrollkästchen deaktiviert, da deren Dialog den Kommentar bereits anzeigt; das Bild erscheint in diesem Dialog. |
| **Ausdruck anwenden** | Ausdruck, der den Messwert vor der Bewertung umrechnet, z. B. eine Shunt-Spannung in einen Strom. Siehe [Ausdruck anwenden](#ausdruck-anwenden). |
| **Ergebnis einer Variable zuweisen** | Nach der Ausführung wird der Messwert in die gewählte Laufzeitvariable geschrieben. Bei einem Schritt mit [Benutzereingabe](09-evaluation-sources.md#benutzereingabe) schreibt **Text wie eingegeben zuweisen** stattdessen den eingegebenen Text. `Timeout`, `NACK`, `No signal`, `Pin mismatch` und `Overflow` werden als Text geschrieben; wird eine solche Variable in einer Berechnung oder einem Grenzwert verwendet, stoppt der Test (siehe [Kapitel 10](10-commands-variables-expressions.md#variablen)). |

### Ausdruck anwenden

Rechnet den Messwert direkt im selben Schritt um, ein eigener *Ausdruck*-Schritt ist dafür nicht nötig. `{sys.Value}` steht für den Wert, den der Schritt gemessen hat; auch Laufzeitvariablen und alle [Operatoren](10-commands-variables-expressions.md#ausdrücke) sind erlaubt.

**Beispiel – Strom über einen 0,1-Ω-Shunt:**

| Einstellung | Wert |
|-------------|------|
| Auswertung | Multimeter, Gleichspannung |
| Ausdruck anwenden | `{sys.Value} / 0.1` |
| Einheit | `A` |
| Grenzwerte | in Ampere, z. B. `0.09` … `0.11` |

- Grenzwerte, Abweichung, Anzeige, Export und *Ergebnis einer Variable zuweisen* verwenden den umgerechneten Wert. Den Wert vor der Umrechnung zeigen die [Ergebnisdetails](#ergebnisdetails).
- Die Einheit des umgerechneten Werts tragen Sie selbst ein. Wählen Sie eine andere Multimeterfunktion oder Oszilloskopmessung, wird die Einheit wieder passend zu dieser Messung gesetzt.
- `Timeout`, `NACK`, `No signal`, `Pin mismatch` und `Overflow` werden nicht umgerechnet. Eine Division durch null ergibt `Overflow`.
- Ein ungültiger Ausdruck oder einer ohne `{sys.Value}` ist ein Ausführungsfehler und beendet den Test.
- Bei *Keine*- und *Ausdruck*-Schritten gibt es das Feld nicht. Um mit den Ergebnissen mehrerer Schritte zu rechnen, verwenden Sie einen [Ausdruck](09-evaluation-sources.md#ausdruck)-Schritt.

### Bestanden-Aktion und Fehlgeschlagen-Aktion

Nach der Bewertung wendet ATLab die **Bestanden-Aktion** an, wenn der Wert innerhalb der Grenzen liegt, andernfalls die **Fehlgeschlagen-Aktion**. Jede Aktion bietet:

| Option | Wirkung |
|--------|---------|
| **Fortfahren** | Mit dem nächsten Schritt weitermachen (Standard). |
| **Wiederholen** | Denselben Schritt erneut ausführen. Nützlich für „Warten bis“-Schleifen, z. B. bei Fehlschlag wiederholen, bis sich eine Spannung eingestellt hat. |
| **Test beenden** | Die Sequenz nach diesem Schritt beenden. Der Lauf wird normal bewertet. |
| **Springe zu** | Mit dem in der Auswahlliste gewählten Schritt weitermachen (vorwärts oder rückwärts). Das Ziel kann in einem beliebigen Modul liegen; die Auswahlliste zeigt Schritte als *Modul / Nr.: Name*; der vollständige Text erscheint beim Darüberfahren mit der Maus. |
| **Kommentar anzeigen** | Den Kommentar in einem Dialog anzeigen, dann mit dem nächsten Schritt weitermachen. Mit **Ergebnis einbinden** zeigt der Dialog zusätzlich den Messwert und dessen Bewertung. **Abbrechen** bricht den Test ab. |
| **Ergebnis invertieren** | Kehrt die Bewertung des Schritts um, *nachdem* die Aktion gewählt wurde. In der Fehlgeschlagen-Aktion bedeutet das „ein Wert außerhalb der Grenzen gilt als bestanden“, in der Bestanden-Aktion „ein Wert innerhalb der Grenzen gilt als fehlgeschlagen“. |

Hinweise:

- Ein sich wiederholender Schritt kann mit der Schaltfläche **Testausführung fortsetzen** in der Werkzeugleiste (oder `Enter`) manuell beendet werden. Die Sequenz fährt dann mit dem nächsten Schritt fort.
- Ohne Verzögerung laufen wiederholte Schritte so schnell wie möglich (mit einer minimalen Pause, damit die Oberfläche reagiert). Eine Verzögerung begrenzt die Abfragerate.
- Ein Sprung zu einem gelöschten oder ignorierten Schritt oder zu einem Schritt in einem deaktivierten Modul protokolliert einen Fehler, markiert den Schritt als fehlgeschlagen und beendet den Test.
- Jede Wiederholung überschreibt das vorherige Ergebnis; nur das letzte zählt. Das gilt auch für Versuche, die mit `Timeout`, `NACK`, `No signal` oder `Pin mismatch` enden.
- Ein Ausführungsfehler (z. B. ein nicht erreichbares Gerät) beendet den Test, ohne dass die Fail-Action greift. Er kann also nie zu einem Bestanden umgedreht werden.

**Beispiel – warten, bis eine Versorgung hochgefahren ist:**

| Schritt | Auswertung | Grenzwerte | Verzögerung | Fehlgeschlagen-Aktion |
|---------|------------|------------|-------------|-----------------------|
| 5 *Warten auf 3V3* | Skript *Query DC Voltage* | 3,2 … 3,4 V | 0,5 s | Wiederholen |

Kombinieren Sie dies mit einer Zählervariable und einem Sprung, wenn Sie ein festes Zeitlimit benötigen.

---

## Relais-Routing

Drei Bereiche stellen die Relais des Test Interface Adapters **für den ausgewählten Schritt** ein. Beim Start des Schritts wird genau diese Konfiguration angewendet; am Testende (oder beim Stoppen) werden alle Relais zurückgesetzt.

### Matrix-Kanäle

| Element | Beschreibung |
|---------|--------------|
| **Matrix H** | Kanal, der mit der High-Seite des Messbusses verbunden wird. |
| **Matrix L** | Kanal, der mit der Low-Seite verbunden wird. |
| Tauschen-Schaltfläche | **Kanäle tauschen** – vertauscht H und L. |
| Prüfspitzen-Schaltfläche | **Externe Prüfspitze aktivieren** – schaltet die externe Prüfspitze statt eines Matrix-Kanals auf. |

Wählen Sie **Off**, um eine Seite unverbunden zu lassen. Die Liste zeigt Kanalnummern mit ihren benutzerdefinierten Namen. Verweist ein Schritt auf einen Kanal, den die angeschlossene Test-Hardware nicht hat, schlägt der Schritt mit *„Matrix Channel is not available.“* fehl.

### Stimulationskanäle / Externe Stimulationskanäle

Ein Kontrollkästchen pro Relais. Haken Sie die Relais an, die während dieses Schritts geschlossen sein sollen. Kanalnamen aus der Registerkarte Konfiguration stehen neben den Nummern.

> **Tipp:** Um einen Stimulus (z. B. die Versorgungsspannung) über viele Schritte aktiv zu halten, wählen Sie alle diese Schritte aus und aktivieren das Relais einmal – die Änderung gilt für die gesamte Auswahl.

## Boundary-Scan-Pins

Hat das Projekt eine [Boundary-Scan-Kette](12-boundary-scan.md), gibt es in jedem Schritt unterhalb der Relais den Bereich **Boundary Scan**, unabhängig von der Auswertungsquelle. Er treibt und prüft Pins der Bausteine auf der Baugruppe. So lässt sich zum Beispiel eine LED einschalten und im selben Schritt ihr Strom messen.

Die Pins **gehören zum Schritt, genau wie die Relais**: Ein Schritt treibt nur die Pins, die er auflistet; aus früheren Schritten wird nichts übernommen. Ist ein Pin in aufeinanderfolgenden Schritten gleich eingestellt, wird er ohne Unterbrechung weiter getrieben.

| Feld | Beschreibung |
|------|--------------|
| **Testmodus** | Eine Schaltfläche pro Baustein, siehe [Testmodus](#testmodus). |
| Aktionstabelle | Eine Zeile pro Pin: **Baustein**, **Pin** (Port und Bezeichnung) und **Aktion**. Zum Ändern die Aktion doppelklicken. |
| Zeile zum Hinzufügen | Baustein, Pin und Aktion wählen, dann **+** klicken. Ein Pin wird pro Schritt höchstens einmal getrieben und einmal geprüft; erneutes Hinzufügen ersetzt die vorhandene Aktion. JTAG- und Versorgungspins sind nicht auswählbar. |
| Schaltfläche **−** | Entfernt die ausgewählte Aktion. |
| **Getriebene Pins prüfen** | Liest zusätzlich jeden auf `0` oder `1` getriebenen Pin zurück, siehe [Pin-Prüfung](#pin-prüfung). Standardmäßig an. |
| **Einschwingzeit (ms)** | Wartezeit zwischen dem Setzen und dem Prüfen der Pins. |

| Aktion | Wirkung |
|--------|---------|
| **Drive 0** / **Drive 1** | Treibt den Pin auf Low bzw. High. Ein Open-Drain-Ausgang kann nicht auf High treiben: Bei *Drive 1* gibt er den Pin frei, und der Pull-up zieht ihn hoch. |
| **Drive Z** | Schaltet den Ausgang ab (nur bei Pins, deren Ausgang abschaltbar ist). |
| **Expect 0** / **Expect 1** | Liest den Pin und prüft seinen Pegel. |

Manche Bausteine schalten mehrere Pins über eine gemeinsame Ausgangsfreigabe. Treibt ein Schritt einen davon und setzt einen anderen auf *Drive Z*, zeigt der Bereich den Konflikt rot an, und der Schritt wird nicht ausgeführt.

### Testmodus

Ein Baustein führt entweder seine Firmware aus, oder er ist im **Testmodus**; dann steuert das Boundary-Register seine Pins (EXTEST). Standardmäßig laufen alle Bausteine normal, Funktionstests brauchen also keine Einstellung.

- Sobald ein Schritt einen Pin eines Bausteins treibt, ist der Baustein im Testmodus. Seine Schaltfläche ist dann an und gesperrt. Alle Pins, die der Schritt nicht auflistet, liegen auf den **sicheren Werten** der BSDL-Datei; meist sind die Ausgänge damit abgeschaltet.
- Mit einem Klick auf die Schaltfläche halten Sie einen Baustein im Testmodus, ohne einen Pin zu treiben – etwa um an einem Netz zu messen, das die Firmware solange nicht treiben darf.
- Eine *Expect*-Aktion allein hält den Baustein nicht an: Der Pegel wird gelesen, während die Firmware läuft. Soll er im Testmodus gelesen werden, die Schaltfläche einschalten.
- Ist ein Baustein in aufeinanderfolgenden Schritten im Testmodus, bleibt er es ohne Unterbrechung. Ein Schritt ohne Testmodus lässt ihn wieder normal laufen.

> **Hinweis:** Ob die Firmware nach dem Testmodus weiterläuft, neu startet oder einen Reset braucht, hängt vom Baustein ab. Folgt ein Funktionstest, bei Bedarf einen Reset oder eine Verzögerung einplanen.

### Ablauf eines Schritts

1. Pins und Bausteine, die der Schritt nicht mehr braucht, werden freigegeben.
2. Die Relais schalten.
3. Die Pins werden gesetzt.
4. Nach der **Einschwingzeit** werden die Pins geprüft.
5. Die **Verzögerung** des Schritts läuft ab, danach wird gemessen.

Wenn die Pins gesetzt werden, muss die Kette bereits versorgt sein. Schaltet ein Relais die Versorgung ein, gehört das in einen früheren Schritt mit ausreichend langer Verzögerung.

### Pin-Prüfung

Der Schritt prüft alle *Expect*-Aktionen und mit **Getriebene Pins prüfen** auch alle Pins mit *Drive 0* oder *Drive 1*. Stimmt ein Pegel nicht, schlägt der Schritt mit dem Ergebnis `Pin mismatch` fehl, und es wird nichts gemessen. Die [Fehlgeschlagen-Aktion](#bestanden-aktion-und-fehlgeschlagen-aktion) greift. Ein Schritt kann sich also wiederholen, bis ein Pin den erwarteten Pegel hat, etwa bis der Bediener einen Taster drückt.

Die [Ergebnisdetails](#ergebnisdetails) nennen die Pins, z. B. `U3 IO(5) (FAULT_N): expected 0, read 1` oder `U1 PB3 (LED_RED): driven 1, read 0`. Ins Ereignisprotokoll kommen sie einmal, wenn der Schritt endgültig fehlgeschlagen ist.

Um nur Pins zu prüfen, ohne etwas zu messen, die Auswertungsquelle **Keine** wählen: Der Schritt besteht, wenn alle Pins stimmen.

**Getriebene Pins prüfen** findet Kurzschlüsse nach GND, VCC oder zu einem anderen Treiber sowie defekte Ausgangstreiber. Eine Unterbrechung weiter im Netz findet es nicht, weil der treibende Pin weiterhin seinen eigenen Pegel liest. Dafür den empfangenden Pin mit einer Expect-Aktion prüfen. Pins ohne Eingangszelle und *Drive Z* werden nicht geprüft; eine Expect-Aktion für denselben Pin hat Vorrang.

Beispiel – eine LED-Ansteuerung prüfen, den LED-Strom messen und danach die laufende Firmware testen:

| Schritt | Auswertung | Bereich Boundary Scan |
|---------|------------|-----------------------|
| *LED-Rückmeldung* | Keine | `U1 PB3 (LED_RED)`: Drive 1 · `U2 PA0 (LED_SENSE)`: Expect 1 |
| *LED-Strom* | Multimeter | `U1 PB3 (LED_RED)`: Drive 1 |
| *Firmware-Version* | Schnittstellenbefehl | *(leer)*: Die Bausteine laufen normal |
