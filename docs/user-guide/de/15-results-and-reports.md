# 15. Testergebnisse & Berichte

ATLab kann das Ergebnis jedes Laufs automatisch als Datendatei (CSV), als formatierten Testbericht (PDF) und/oder als Ergebnisdatei für Auswerteprogramme (JSON) exportieren und die Ergebnisse aller Läufe in einer Datenbank (SQLite) sammeln.

## Automatischen Export aktivieren

Registerkarte **Konfiguration** → **Projekteinstellungen** → **Testausführungseinstellungen**:

1. **Seriennummer abfragen** aktivieren (erforderlich – die Seriennummer ist Teil des Dateinamens).
2. **Testergebnis speichern** aktivieren.
3. **Immer** oder **Nur wenn bestanden** wählen.
4. Optional **In Unterordner Pass / Fail sortieren** aktivieren.
5. Beliebige von **Testdaten exportieren (CSV)**, **Ergebnisdatei für Auswertung exportieren (JSON)** und **Testbericht exportieren (PDF)** aktivieren.
6. Für jedes aktivierte Format im Feld unter seiner Checkbox den **Ausgabeordner** festlegen. Formate können sich einen Ordner teilen. Der Ordner wird bei Bedarf angelegt. Ein relativer Pfad wie `Ergebnisse` beginnt beim Ordner der Projektdatei.
7. Um die Ergebnisse aller Läufe an einem Ort zu sammeln, **Ergebnisse in Datenbank speichern (SQLite)** aktivieren und die Datenbankdatei auswählen (siehe [Ergebnisdatenbank](#ergebnisdatenbank)).

## Wann Dateien geschrieben werden

Dateien werden am Ende eines mit **Testausführung starten** oder **Dauertest starten** (bei jedem Durchlauf) begonnenen Laufs geschrieben, wenn der Lauf mit **Test bestanden** oder **Test fehlgeschlagen** endet. Bei *Nur wenn bestanden* werden fehlgeschlagene Läufe nicht exportiert.

Keine Dateien entstehen bei Läufen, in denen kein Schritt ausgeführt wurde (alle auf **Schritt ignorieren** gesetzt), bei abgebrochenen Läufen, bei durch einen Ausführungsfehler beendeten Läufen, bei Läufen ab dem ausgewählten Schritt und bei Einzelschritt-Ausführungen.

Jeder Export erzeugt eine Meldung im Ereignisprotokoll, z. B. `PDF exported to 'D:\Results\PB-2026001_2026-10-17_14-03-22.pdf'.` Jedes Format wird für sich geschrieben, ein Problem bei einem betrifft die anderen also nicht. Hat ein aktiviertes Format keinen Ausgabeordner, wird es übersprungen und der Fehler *„No output path for the CSV export provided.“* (bzw. PDF / JSON) protokolliert; die anderen Formate werden trotzdem geschrieben. Das gilt auch, wenn ein Ordner nicht erreichbar ist, etwa weil eine Netzwerkfreigabe offline ist.

Für die Datenbank gelten dieselben Regeln: Ein Lauf wird immer dann eingetragen, wenn für ihn auch Dateien geschrieben würden. Ist keine Datenbankdatei angegeben, wird der Fehler *„No file for the result database provided.“* protokolliert.

## Dateinamen

```
<Seriennummer>_<JJJJ-MM-TT>_<HH-mm-ss>.csv
<Seriennummer>_<JJJJ-MM-TT>_<HH-mm-ss>.pdf
<Seriennummer>_<JJJJ-MM-TT>_<HH-mm-ss>.json
```

Datum und Uhrzeit sind der Beginn des Laufs. Beispiel: `Prototype-001_2026-10-18_18-50-00.pdf`.

- Zeichen, die in Dateinamen nicht erlaubt sind (`\ / : * ? " < > |`), werden durch `_` ersetzt. In den Dateien selbst und in der Datenbank steht die Seriennummer wie eingegeben, nur ohne Leerzeichen am Anfang und Ende.
- Beim Dauertest kommt die Nummer des Durchlaufs hinzu, z. B. `Prototype-001_2026-10-18_18-50-00_Loop3.pdf`.
- Vorhandene Dateien werden nie überschrieben: Gibt es schon eine Datei mit demselben Namen, wird ` (2)` angehängt.

## Ordner

Standardmäßig werden die Dateien direkt in den Ausgabeordner ihres Formats geschrieben. Mit **In Unterordner Pass / Fail sortieren** landen sie je nach Ergebnis des Laufs in einem Unterordner:

```
<Ausgabeordner>\Pass\<Seriennummer>_<JJJJ-MM-TT>_<HH-mm-ss>.*
<Ausgabeordner>\Fail\<Seriennummer>_<JJJJ-MM-TT>_<HH-mm-ss>.*
```

Die Unterordner werden bei Bedarf angelegt. Sie heißen unabhängig von der Oberflächensprache immer `Pass` und `Fail`. Ein Lauf gilt als fehlgeschlagen, wenn irgendein Schritt fehlgeschlagen ist, auch einer mit **Vom Export ausschließen**. Bei *Nur wenn bestanden* wird nur der Ordner `Pass` verwendet. Bei der Datenbank gibt es keine Unterordner; bestandene und fehlgeschlagene Läufe stehen in derselben Datei.

## Welche Schritte enthalten sind

Alle Dateien und die Datenbank enthalten nur Schritte, die

- in diesem Lauf ausgeführt wurden,
- nicht als **Schritt ignorieren** markiert sind und
- nicht als **Vom Export ausschließen** markiert sind.

Die Schritte stehen in der Reihenfolge, in der sie gelaufen sind. Läuft ein Schritt im selben Lauf erneut, etwa nach einem *Springe zu*, erscheint er bei jeder Ausführung mit seinem eigenen Wert. Ein Schritt mit *Wiederholen* erscheint nur einmal, mit seinem letzten Versuch.

## CSV-Datendatei

Trotz der Endung `.csv` ist die Datei **tabulatorgetrennt** (UTF-8). Sie lässt sich direkt in Excel oder LibreOffice Calc öffnen; wählen Sie bei Nachfrage *Tabulator* als Trennzeichen.

| Spalte | Inhalt |
|--------|--------|
| Module | Name des Moduls |
| Step | Schrittnummer innerhalb des Moduls |
| Name | Name des Schritts |
| Lower Limit | Untergrenze (reine Zahl, `.` als Dezimaltrennzeichen) |
| Measured Value | Messwert oder `Timeout` / `NACK` / `No signal` / `Pin mismatch` / `Overflow` |
| Upper Limit | Obergrenze |
| Unit | Einheitentext (ohne Klammern) |
| Deviation (%) | Abweichung vom Sollwert, leer bei Sollwert 0 |
| Result | `Pass` oder `Fail` |
| Details | Zusätzliche Meldungen des Schritts, z. B. fehlgeschlagene Antwortprüfungen oder Boundary-Scan-Pins, getrennt durch `; `, leer, wenn keine vorhanden sind. Dieselben Zeilen wie `steps[].details` in der JSON-Datei. |

Die Spaltenüberschriften und Werte sind unabhängig von der Oberflächensprache englisch, damit Auswertungsskripte stabil bleiben. Zahlen werden ohne SI-Präfixe geschrieben; ein als `1,3mA` angezeigter Wert erscheint als `0.0013`.

## JSON-Ergebnisdatei

Die JSON-Datei enthält dieselben Schritte wie die CSV-Datei und zusätzlich die Metadaten des Laufs, sodass jede Datei für sich vollständig ist. Sie ist für Auswerteprogramme und Skripte gedacht (Statistik, Ausbeute, Trends), nicht für die Tabellenkalkulation; [ATLab Analyzer](16-analyzer.md) liest diese Dateien. Feldnamen, Aufzählungswerte und Zahlen sind unabhängig von der Oberflächensprache.

```json
{
  "formatId": "0xA71AB-RESULT",
  "formatVersion": 1,
  "run": {
    "serialNumber": "Prototype-001",
    "startTime": "2026-10-18T18:50:00+02:00",
    "durationSeconds": 83.4,
    "overallResult": "Pass",
    "failedSteps": 0,
    "operator": "jdoe",
    "station": "LAB-PC-01",
    "runMode": "Single",
    "loopIndex": null
  },
  "project": {
    "name": "Powerboard EOL",
    "fileHash": "sha256:9f2c…",
    "hasUnsavedChanges": false,
    "atlabVersion": "1.0.0"
  },
  "deviceUnderTest": { "deviceName": "Powerboard", "revision": "B", "variant": "24V", "partNumber": "PB-100" },
  "testHardware": { "name": "compact Test Interface Adapter", "serialNumber": "…", "firmwareVersion": "…", "isSimulator": false },
  "testEquipment": [ { "name": "DMM", "identification": "KEITHLEY,DMM6500,…" } ],
  "notes": null,
  "steps": [
    {
      "moduleId": "3f1e…", "module": "Power Supply",
      "stepId": "a92b…", "number": 1, "name": "VCC 3V3",
      "lowerLimit": 3.2, "upperLimit": 3.4, "unit": "V",
      "status": "Measured", "value": 3.301, "deviationPercent": 0.03,
      "result": "Pass", "details": null
    }
  ]
}
```

| Feld | Inhalt |
|------|--------|
| `formatId`, `formatVersion` | Kennzeichnen die Datei als ATLab-Testergebnis und ihre Formatversion. |
| `run.startTime` | Beginn des Laufs (ISO 8601 mit UTC-Versatz). Die Dateinamen verwenden dieselbe Zeit. |
| `run.overallResult`, `run.failedSteps` | Ergebnis des gesamten Laufs, einschließlich fehlgeschlagener Schritte, die vom Export ausgeschlossen sind. |
| `run.operator`, `run.station` | Benutzername des Betriebssystems und Computername. |
| `run.runMode`, `run.loopIndex` | `Single` oder bei Dauertest `Continuous` mit der Nummer des Durchlaufs (ab 1). |
| `project.fileHash` | SHA-256 der Projektdatei auf dem Datenträger. Läufe mit gleichem Hash verwendeten dieselbe Sequenz und dieselben Grenzwerte. `null`, wenn das Projekt nie gespeichert wurde. |
| `project.hasUnsavedChanges` | `true`, wenn das Projekt ungespeicherte Änderungen hatte; der Lauf passt dann eventuell nicht zu `fileHash`. |
| `testHardware.isSimulator` | `true` für Läufe im Simulatormodus. Diese sollten nicht in Produktionsstatistiken einfließen. |
| `testEquipment` | Geräte mit **In Testbericht aufnehmen** und ihre Identifikation (`null`, wenn das Gerät nicht geantwortet hat). |
| `steps[].moduleId`, `steps[].stepId` | Feste IDs aus der Projektdatei. Sie ändern sich nicht, wenn Module oder Schritte umbenannt, umnummeriert oder verschoben werden, sodass derselbe Schritt über mehrere Läufe verglichen werden kann. |
| `steps[].unit` | Einheit wie im Schritt eingegeben. Eine Einheit in geschweiften Klammern (z. B. `{°C}`) wird ohne SI-Präfix angezeigt, siehe [Name, Grenzwerte und Einheit](08-building-test-sequences.md#name-grenzwerte-und-einheit). Anders als in der CSV-Datei und im PDF-Bericht bleiben die Klammern in der JSON-Datei erhalten, damit Auswertewerkzeuge die Werte genauso formatieren können. |
| `steps[].status` | `Measured`, `NoValue` (Schritt liefert keinen Wert), `Timeout`, `NACK`, `Overflow`, `NoSignal` (Oszilloskop-Kurve ohne messbares Signal), `PinMismatch` (falscher Pegel eines Boundary-Scan-Pins) oder `Unknown`. |
| `steps[].value` | Messwert ohne SI-Präfix (`1,3mA` → `0.0013`); `null`, außer bei `status` = `Measured`. |
| `steps[].details` | Zusätzliche Meldungen des Schritts, z. B. fehlgeschlagene Antwortprüfungen; `null`, wenn keine vorhanden sind. |

## Ergebnisdatenbank

Mit **Ergebnisse in Datenbank speichern (SQLite)** trägt ATLab jeden Lauf in die ausgewählte Datenbankdatei ein. Mit **…** wählen Sie eine vorhandene Datenbank oder geben einen Namen für eine neue ein, die beim ersten Lauf angelegt wird. Bereits gespeicherte Läufe bleiben erhalten. Projekte, die dieselbe Datei verwenden, teilen sich eine Datenbank. Die Datei lässt sich mit jedem SQLite-Werkzeug lesen, z. B. mit DB Browser for SQLite, Python oder über ODBC in Excel. [ATLab Analyzer](16-analyzer.md) wertet die Datenbank genauso aus wie die JSON-Dateien.

> Verwenden Sie eine lokale Datei und für jeden Prüf-PC eine eigene Datenbank. Auf Netzwerkfreigaben funktioniert die Dateisperre von SQLite nicht zuverlässig, die Datenbank könnte beschädigt werden.

Die Datenbank enthält dieselben Daten wie die [JSON-Ergebnisdatei](#json-ergebnisdatei), mit denselben Werten und den Feldnamen in `snake_case`:

| Tabelle | Inhalt |
|---------|--------|
| `runs` | Eine Zeile pro Lauf: Seriennummer, Startzeit, Ergebnis, Bediener, Prüfplatz, Projekt, Prüfling und Test-Hardware. `start_time` enthält den UTC-Versatz; zum Sortieren und Filtern eignet sich `start_time_utc`. |
| `step_results` | Eine Zeile pro ausgeführtem Schritt, über `run_id` mit dem Lauf verknüpft. `position` ist die Reihenfolge der Ausführung, `details` ein JSON-Array. |
| `run_equipment` | Die Prüfmittel jedes Laufs, ebenfalls über `run_id` verknüpft. |

Beispiel: Fehleranzahl und Mittelwert jedes Schritts eines Projekts

```sql
SELECT s.name,
       COUNT(*)                 AS executions,
       SUM(s.result = 'Fail')   AS failed,
       AVG(s.value)             AS mean
FROM step_results s
JOIN runs r ON r.id = s.run_id
WHERE r.project_name = 'Powerboard EOL' AND r.is_simulator = 0
GROUP BY s.step_id
ORDER BY failed DESC;
```

Hat ein anderes Programm die Datenbank gesperrt, z. B. ein Datenbank-Browser mit ungespeicherten Änderungen, wartet ATLab bis zu 10 Sekunden. Danach wird der Lauf nicht eingetragen und ein Fehler protokolliert.

## PDF-Testbericht

Der Bericht wird in der aktuellen Oberflächensprache (Deutsch oder Englisch) erzeugt. Zwei Beispieldurchläufe liegen im Repository, jeweils mit Bericht und Datendatei: Prototype-001 ([PDF](../../Prototype-001_2026-10-18_18-50-00.pdf), [CSV](../../Prototype-001_2026-10-18_18-50-00.csv)) und Prototype-002 ([PDF](../../Prototype-002_2026-10-18_18-50-52.pdf), [CSV](../../Prototype-002_2026-10-18_18-50-52.csv)).

Inhalt:

1. **Kopf** – ATLab-Logo, Titel *Testbericht – \<Prüflingsname\> …*.
2. **Testinformationen** – Projektname, Bediener (Benutzername des Betriebssystems), Datum und Uhrzeit des Laufbeginns sowie Testdauer.
3. **Prüfling (DUT)** – Seriennummer, Gerätename, Revision, Variante, Teilenummer (aus der [Registerkarte Dokumentation](13-documentation-tab.md#prüfling-dut)).
4. **Zusätzliche Informationen** – nur wenn ausgefüllt.
5. **Gesamtergebnis** – ein großes **BESTANDEN** (grün) oder **FEHLGESCHLAGEN** (rot). Sind fehlgeschlagene Schritte vom Export ausgeschlossen, nennt ein Hinweis darunter deren Anzahl. Läufe im Simulatormodus sind hier als simuliert gekennzeichnet.
6. **Ergebnistabelle** – Schritt, Name, Untergrenze, Messwert, Obergrenze und ein Bestanden/Fehlgeschlagen-Symbol, gruppiert nach Modulen mit einer Überschriftszeile je Modul. Unter einem fehlgeschlagenen Schritt stehen seine zusätzlichen Meldungen, z. B. eine fehlgeschlagene Antwortprüfung.
7. **Verwendete Prüfmittel**
   - *Test-Hardware*: Name, Seriennummer und Firmware-Version des Test Interface Adapters. Bei Läufen im Simulatormodus nicht enthalten.
   - *Prüfmittel*: jedes Gerät mit aktivierter Option **In Testbericht aufnehmen**, mit der Antwort auf seine **Identifikationsabfrage** (z. B. den `*IDN?`-String) oder `-`, wenn es nicht geantwortet hat.
8. **Fehlgeschlagene Schritte auf der Platine** – ein Bild der Platine für jeden fehlgeschlagenen Schritt (höchstens 10; gibt es mehr, steht das im Bericht). Die Netze des Schritts sind in den Farben der [Platinenansicht](14-running-tests.md#platinenansicht) gezeichnet, darunter steht die Legende. Seite und Lagen werden unter [Platinenbilder im Bericht](06-configuration.md#platinenbilder-im-bericht) eingestellt. Dieser Abschnitt erscheint nur, wenn das Projekt eine Platine hat und die Option **Fehlgeschlagene Schritte auf der Platine zeigen** eingeschaltet ist (unter **Testbericht exportieren (PDF)** in den [Projekteinstellungen](06-configuration.md#projekteinstellungen)).
9. **Oszilloskop-Kurven** – die Kurve jedes ausgeführten [Oszilloskop](09-evaluation-sources.md#oszilloskop)-Schritts mit Messung und Ergebnis, dargestellt wie in der [Oszilloskop-Ansicht](14-running-tests.md#oszilloskop-ansicht): mit den Pegeln, bei einer Hüllkurve mit Band und den Punkten außerhalb. Der Abschnitt erscheint, wenn **Oszilloskop-Kurven einfügen** eingeschaltet ist (Standard, unter **Testbericht exportieren (PDF)** in den [Projekteinstellungen](06-configuration.md#projekteinstellungen)).
10. **Fußzeile** – ATLab-Version und Seitenzahl.

Das Gesamtergebnis im Bericht ist das Ergebnis des **gesamten Laufs**, wie in der Registerkarte Testen, den Unterordnern `Pass` / `Fail` und der JSON-Datei. Ein fehlgeschlagener Schritt mit **Vom Export ausschließen** erscheint nicht in der Tabelle, der Bericht zeigt aber trotzdem **FEHLGESCHLAGEN** mit dem Hinweis *„1 fehlgeschlagener Schritt ist in diesem Bericht nicht aufgeführt.“*

> Beim Erzeugen des Berichts, der JSON-Datei oder des Datenbankeintrags wird jedes Gerät mit *In Testbericht aufnehmen* abgefragt (einmal pro Lauf, auch wenn mehrere aktiviert sind). Ein ausgeschaltetes Gerät verzögert den Export um seinen Timeout und wird im Bericht mit `-` und in der JSON-Datei und der Datenbank mit `null` aufgeführt.
