# 6. Registerkarte Konfiguration

Die Registerkarte **Konfiguration** enthält die projektweiten Einstellungen. Alles hier wird in der Projektdatei gespeichert.

![Registerkarte Konfiguration](images/Configuration_Tab_de.png)

Sie besteht aus fünf Bereichen:

- [Kanalbezeichnungen](#kanalbezeichnungen)
- [Geräte-Manager](#geräte-manager)
- [Laufzeitvariablen](#laufzeitvariablen)
- [Projekteinstellungen](#projekteinstellungen)
- [Platine und Netze](#platine-und-netze)

---

## Kanalbezeichnungen

Geben Sie den Relaiskanälen der Test-Hardware sprechende Namen wie `GND`, `VIN 12V` oder `TP12 3V3`. Es gibt drei Spalten:

| Spalte | Kanäle |
|--------|--------|
| **Matrix-Kanäle** | Messmatrix-Kanäle, in jedem Schritt als Matrix H / Matrix L wählbar |
| **Stimulationskanäle** | Stimulationsrelais |
| **Ext. Stimulationskanäle** | Externe Stimulationsrelais |

Die Zeilenanzahl entspricht der angeschlossenen Test-Hardware (bzw. dem Simulator). Die Namen erscheinen in den Relaisauswahlen der Schrittkonfiguration (als `<Nummer> <Name>`) und machen Sequenzen deutlich leichter lesbar und prüfbar. Lassen Sie ungenutzte Kanäle leer.

Ist **Netznamen als Kanalbezeichnungen verwenden** eingeschaltet, heißt jeder Kanal stattdessen wie das Netz an seinen Pins der Test-Hardware (zugeordnet unter [Platine und Netze](#platine-und-netze)):

- MEAS-Kanäle bekommen ihr Netz,
- Stimulationskanäle das Netz an Out (oder, falls dort keines ist, an In),
- externe Stimuli das Netz an H (oder an L).

Vom Netznamen wird nur der letzte Teil des Pfads verwendet (`/SENSE/VREF` wird zu `VREF`). Ändern sich die Netze, ändern sich die Bezeichnungen mit; ein Kanal ohne Netz bleibt ohne Bezeichnung. Solange die Option eingeschaltet ist, lassen sich die Bezeichnungsfelder nicht bearbeiten. Eigene Bezeichnungen bleiben im Projekt erhalten und erscheinen wieder, sobald die Option ausgeschaltet wird.

> **Tipp:** In der Matrix-Auswahl können Sie die Kanalnummer über die Tastatur eingeben, um direkt dorthin zu springen.

---

## Geräte-Manager

Der Geräte-Manager listet die externen Geräte, mit denen Schritte kommunizieren können: Messgeräte wie Multimeter und Netzteile oder ein Prüfling mit eigener serieller/TCP-Schnittstelle.

- **+** (**Neues Gerät hinzufügen**) legt ein Gerät `New Device` mit Schnittstelle *Serial Port* an.
- **−** (**Gerät entfernen**) löscht das ausgewählte Gerät.
- Wählen Sie rechts in der Tabelle ein Gerät aus, um es links zu bearbeiten. Eine lange Ressourcenangabe endet in der Tabelle mit „…“; beim Überfahren mit der Maus wird sie vollständig angezeigt.

Schritte verweisen über eine interne ID auf Geräte; Umbenennen eines Geräts stört daher keine Schritte. Löschen dagegen schon: Solche Schritte schlagen dann mit *„Target Device ID … not found.“* fehl.

### Gemeinsame Felder

| Feld | Beschreibung |
|------|--------------|
| **Gerätename** | Name in den Schritt-Editoren und im Testbericht. |
| **In Testbericht aufnehmen** | Führt das Gerät im PDF-Bericht unter *Verwendete Prüfmittel* auf. |
| **Identifikationsabfrage** | Befehl, der beim Erzeugen eines Berichts gesendet wird, z. B. `*IDN?`. Die Antwort (Hersteller, Modell, Seriennummer, Firmware) erscheint im Bericht. Nur wirksam, wenn *In Testbericht aufnehmen* aktiv ist. |
| **Schnittstelle** | `Serial Port`, `TCP/IP` oder `VISA`. Die übrigen Felder hängen davon ab. |

### Serial Port (serielle Schnittstelle)

| Feld | Standard | Beschreibung |
|------|----------|--------------|
| **Port** | – | COM-Port (Windows) oder `/dev/tty…` (Linux). Die Liste zeigt die auf diesem Rechner gefundenen Ports. |
| **Baudrate** | 115200 | |
| **Datenbits** | 8 | |
| **Parität** | None | |
| **Stoppbits** | One | |
| **Handshake** | None | |
| **Abschlusszeichen** | NONE | Wird an jeden gesendeten Befehl angehängt: `NONE`, `LF`, `CR` oder `CRLF`. |
| **Framing-Modus** | Chunk | Wie das Ende einer Antwort erkannt wird (siehe unten). |
| **Timeout (ms)** | 100 | Nur bei *Timeout Based*: die Pause, die eine Antwort beendet. |

**Framing-Modi**

| Modus | Eine Antwort ist vollständig, wenn … |
|-------|--------------------------------------|
| **Chunk** | … überhaupt Daten empfangen wurden (der erste Block ist die Antwort). Schnell, lange Antworten können aber abgeschnitten werden. |
| **LF Terminated** | … ein Zeilenvorschub (`\n`) eintrifft. Am besten für SCPI-Geräte über seriell. |
| **CRLF Terminated** | … die Folge `\r\n` eintrifft. |
| **Timeout Based** | … für die eingestellte *Timeout (ms)* kein weiteres Byte eingetroffen ist. Gut für binäre Protokolle ohne Abschlusszeichen. |

### TCP/IP (Raw-Socket)

| Feld | Standard | Beschreibung |
|------|----------|--------------|
| **IP-Adresse** | – | z. B. `192.168.20.2` |
| **Port** | 5025 | 5025 ist der übliche SCPI-RAW-Port. |
| **Timeout (ms)** | 2000 | Verbindungs-Timeout. |
| **Abschlusszeichen** | LF | Wird an jeden Befehl angehängt. Eine Antwort ist vollständig, sobald sie mit diesem Zeichen endet oder 100 ms lang nichts mehr nachkommt. |

### VISA (Windows, erfordert NI-VISA)

| Feld | Standard | Beschreibung |
|------|----------|--------------|
| **Ressource** | – | VISA-Ressourcenstring, z. B. `USB0::0x1AB1::0x0588::DM3R123456::INSTR` oder `TCPIP0::192.168.1.10::inst0::INSTR`. Die Liste zeigt alle von NI-VISA gefundenen USB-, GPIB-, seriellen (ASRL) und TCPIP-Ressourcen. |
| **Timeout (ms)** | 2000 | VISA-I/O-Timeout. |
| **Abschlusszeichen** | LF | Beendet gelesene Antworten und wird an jeden Befehl angehängt, der nicht schon damit endet. |

> **Hinweis:** Mit `NONE` schreibt VISA Befehle genau so, wie sie eingegeben sind. Braucht Ihr Gerät dann trotzdem ein Abschlusszeichen (typisch bei `::SOCKET`-Ressourcen), hängen Sie es selbst an, z. B. `MEAS:VOLT?{hex:0A}`. Siehe [Befehle, Variablen & Ausdrücke](10-commands-variables-expressions.md#kodierungsblöcke).

### Geräteprofil

Messgeräte verschiedener Hersteller verstehen unterschiedliche Befehle. Ein Geräteprofil beschreibt, welche Befehle eine Gerätefamilie erwartet; erst damit können [Multimeter](09-evaluation-sources.md#multimeter)- und [Oszilloskop](09-evaluation-sources.md#oszilloskop)-Schritte das Gerät nutzen. Das Feld **Geräteprofil** listet die mitgelieferten und Ihre eigenen Profile, jeweils mit der Geräteart:

| Auswahl | Wirkung |
|---------|---------|
| **Keins** | Das Gerät ist kein Messgerät (Standard). Skript- und Gerätebefehl-Schritte können es trotzdem ansprechen. |
| Ein mitgeliefertes Profil, z. B. **Rigol DM858 / DM858E (Multimeter)** | Befehle für diese Gerätefamilie, die ATLab mitbringt. Die Kopieren-Schaltfläche daneben legt eine Kopie in Ihrem Profilordner an, die Sie dort anpassen können. |
| Ein eigenes Profil, z. B. **Rigol DM858 / DM858E (Multimeter, eigenes)** | Ein Profil aus Ihrem Profilordner. |
| **Profildatei** | Eine JSON-Datei an beliebiger Stelle, etwa auf einem Netzlaufwerk, das sich mehrere Prüfplätze teilen. Sie wählen sie über die Ordner-Schaltfläche aus; bis dahin gilt das bisherige Profil weiter. Liegt die Datei im Projektordner, wird ihr Pfad relativ gespeichert, sodass sich das Projekt samt Datei verschieben lässt. |

Die mitgelieferten Profile liegen im Ordner `InstrumentProfiles` neben `ATLab.exe`; jedes Update ersetzt sie. Eigene Profile gehören nach `%LOCALAPPDATA%\ATLab\InstrumentProfiles`, den die Ordner-Schaltfläche neben der Liste öffnet. Jede JSON-Datei dort erscheint in der Liste. Trägt eine denselben Dateinamen wie ein mitgeliefertes Profil, ersetzt sie dieses für alle Geräte, die es verwenden. Das Projekt speichert nur den Dateinamen; auf einem anderen PC nutzt das Gerät also das dortige Profil gleichen Namens. Fehlt es dort, steht es als *nicht gefunden* in der Liste, eine unlesbare Datei als *fehlerhaft*. Änderungen an einem Profil gelten ab dem nächsten Schritt.

Multimeter funktionieren an jeder Schnittstelle. Oszilloskope brauchen TCP/IP oder VISA, weil sie die Kurve als Binärblock senden.

Bei einem Oszilloskop-Profil erscheint unter dem Profil **Tastkopffaktor** mit einem Feld je Kanal, z. B. `10` für einen 10:1-Tastkopf. Da ATLab das Oszilloskop zu Beginn jedes Laufs zurücksetzt, stellt es den Tastkopffaktor bei jedem Oszilloskop-Schritt selbst ein – für den gemessenen Kanal und den Triggerkanal. Leere Felder gelten als 1:1. Hat das Profil keine Tastkopf-Befehle, bleibt der am Oszilloskop eingestellte Faktor erhalten.

#### Multimeter-Profile

| Profil | Multimeter | Hinweise |
|--------|------------|----------|
| **Keysight Truevolt 34460A / 34461A** | Keysight 34460A, 34461A | |
| **Keysight Truevolt 34465A / 34470A** | Keysight 34465A, 34470A | Zusätzlich die Bereiche 1 µA, 10 µA und 1 GΩ sowie Thermoelemente. |
| **Keithley DMM6500** | Keithley DMM6500 | Braucht den SCPI-Befehlssatz (nicht TSP); umstellen lässt er sich am Gerät unter *System > Settings*. |
| **Rohde & Schwarz HMC8012** | R&S HMC8012 | Keine Periodendauer. Temperatur nur mit PT100/PT500/PT1000. |
| **Rigol DM858 / DM858E** | Rigol DM858, DM858E | Den 10-A-Bereich hat nur das DM858; beim DM858E endet er bei 3 A. |
| **Rigol DM3058 / DM3058E** | Rigol DM3058, DM3058E | Eigener Befehlssatz von Rigol, Messbereiche werden als Index gesendet. Keine Temperatur, Kapazität nur mit automatischem Messbereich. |
| **Siglent SDM3065X / SDM3055** | Siglent SDM3065X, SDM3055 | |
| **Siglent SDM3045X** | Siglent SDM3045X | Kein Auto-Zero, kein AC-Filter, keine Torzeit. |

Der Schritteditor bietet nur die Funktionen, Messbereiche und Optionen an, die das Profil des gewählten Multimeters kennt.

**Multimeter-Profildatei**

```json
{
  "kind": "multimeter",
  "name": "Rigol DM858 / DM858E",
  "reset": [ "*RST", "*CLS" ],
  "errorQuery": "SYST:ERR?",
  "read": "READ?",
  "readTimeoutMs": 5000,
  "maps": {
    "tempSensor": { "PT100_4W": "FRTD,385", "TC_K": "TC,K" }
  },
  "functions": {
    "DC_VOLTAGE": {
      "configure": [ "CONF:VOLT:DC" ],
      "autoRange": [ "VOLT:DC:RANG:AUTO ON" ],
      "range": [ "VOLT:DC:RANG {range}" ],
      "ranges": [ 0.1, 1, 10, 100, 1000 ],
      "options": {
        "nplc": { "values": [ "0.4", "5", "20" ], "default": "20", "commands": [ "VOLT:DC:NPLC {value}" ] }
      }
    },
    "TEMPERATURE": {
      "configure": [ "CONF:TEMP {sensor|tempSensor}", "UNIT:TEMP C" ],
      "options": {
        "sensor": { "values": [ "PT100_4W", "TC_K" ], "default": "PT100_4W", "commands": [] }
      }
    }
  }
}
```

(gekürzt; das mitgelieferte Profil enthält alle Funktionen)

| Schlüssel | Beschreibung |
|-----------|--------------|
| `kind` / `name` | `multimeter` und der Name, der im Geräte-Manager und in den Protokollen erscheint. |
| `reset` | Wird einmal pro Testlauf beim ersten Multimeter-Schritt gesendet, damit jeder Lauf von einem bekannten Zustand ausgeht. |
| `errorQuery` | Wird nach dem Einstellen gelesen, bis sie den Code `0` meldet. Ein Fehler bricht den Schritt mit der Meldung des Geräts ab. Leer lassen, um die Prüfung zu überspringen. |
| `read` / `readTimeoutMs` | Abfrage, die eine Messung auslöst und ihren Wert liefert, und wie lange auf die Antwort gewartet wird. Lange Integrations- und Torzeiten werden zum Timeout addiert. |
| `functions` | Ein Eintrag je Funktion des Geräts: `DC_VOLTAGE`, `AC_VOLTAGE`, `DC_CURRENT`, `AC_CURRENT`, `RESISTANCE`, `RESISTANCE_4W`, `FREQUENCY`, `PERIOD`, `CAPACITANCE`, `TEMPERATURE`, `DIODE`, `CONTINUITY`. |
| `configure` | Befehle, die die Funktion auswählen. |
| `autoRange` / `range` / `ranges` | Befehle für den automatischen und für einen festen Messbereich (`{range}` ist der Bereichswert) sowie die Bereiche, die der Schritteditor anbietet. Ohne `range` misst die Funktion nur mit automatischem Bereich. |
| `read` (in einer Funktion) | Ersetzt für diese Funktion das `read` des Profils. |
| `options` | Weitere Einstellungen der Funktion, jeweils mit ihren Werten `values`, einem Standardwert `default` und den Befehlen `commands`, die sie setzen (`{value}`). `labels` legt Anzeigetexte für Werte fest, `unit` formatiert Zahlenwerte (etwa `s` für eine Torzeit). Die Optionen `nplc`, `rate`, `inputImpedance`, `autoZero`, `acBandwidth`, `aperture` und `sensor` erscheinen mit übersetztem Namen, Werte wie `ON`, `OFF`, `SLOW` oder `PT100_4W` mit übersetztem Text. Eine Option lässt sich auch als Platzhalter in den Befehlen der Funktion verwenden, z. B. `{sensor}`. |
| `maps` | Übersetzt Werte in die Begriffe des Geräts, wie bei Oszilloskopen: `{sensor\|tempSensor}` sendet den Eintrag der Zuordnung `tempSensor`. |

Die Befehle gehen in dieser Reihenfolge hinaus: `configure`, der Messbereich, dann die Optionen. ATLab sendet die Einstellungen nur, wenn sie sich vom vorigen Multimeter-Schritt unterscheiden oder wenn zwischendurch ein Skript- oder Gerätebefehl-Schritt mit dem Gerät gesprochen hat. Sonst misst der Schritt nur, was bei langen Abläufen viel Zeit spart.

> **Hinweis:** Die mitgelieferten Multimeter-Profile entstanden anhand der Programmierhandbücher und wurden nur gegen ein simuliertes Gerät getestet; die Profile für DMM6500 und DM3058 sogar ohne vollständiges Handbuch. Lehnt Ihr Multimeter einen Befehl ab, zeigen die [Ergebnisdetails](08-building-test-sequences.md#ergebnisdetails) des fehlgeschlagenen Schritts, welcher es war; korrigieren Sie ihn dann in Ihrer Kopie des Profils.

#### Oszilloskop-Profile

Mitgelieferte Oszilloskop-Profile:

| Profil | Oszilloskope | Hinweise |
|--------|--------------|----------|
| **R&S RTB2000** | R&S RTB2000 (RTB22, RTB24) | Vermutlich auch RTM3000 und RTA4000, die denselben Befehlssatz verwenden. |
| **R&S RTC1000** | R&S RTC1002 | 2 Kanäle. Der Offset wird als vertikale Position gesetzt (`CHAN:POS`, ±4 Teilungen), weil das RTC1002 `CHAN:OFFS` ablehnt. Liest die Abtastwerte der gesamten Aufnahme (`DMAX`), nicht die Bildschirmpunkte. |
| **Keysight InfiniiVision X** | Keysight InfiniiVision 1000X (einschließlich EDUX1052A/G), 2000X, 3000T und 4000X | Liest die gesamte Aufnahme (`:WAV:POIN:MODE RAW`). |
| **Rigol DS1000Z / MSO1000Z** | Rigol DS1054Z, DS1104Z und verwandte Modelle | Liest die 1200 Bildschirmpunkte. Kein externer Triggereingang. |
| **Rigol DHO800 / DHO900 / DHO1000** | Rigol DHO804, DHO814, DHO914, DHO1074 und verwandte Modelle | Liest die Bildschirmpunkte mit 16-Bit-Auflösung. `EXT` nur bei Modellen mit externem Triggereingang. |
| **Tektronix TBS1000C / TBS2000B** | Tektronix TBS1000C und TBS2000B | Die Triggerflanke **Beide** steht nicht zur Verfügung. Wie bei der MSO-Serie keine Fehlerprüfung. |
| **Tektronix MSO 4/5/6 Series** | Tektronix MSO44/46, MSO54/56/58, MSO64 | Der Trigger `EXT` ist der AUX-Eingang. Der Tastkopffaktor wird als externe Dämpfung gesetzt, zusätzlich zu dem, was das Gerät von einem TekVPI-Tastkopf selbst erkennt; für solche Tastköpfe also 1 lassen. Diese Geräte haben keine Fehlerwarteschlange, die zur Prüfung von ATLab passt; ein abgelehnter Befehl wird daher nicht gemeldet, und der Schritt scheitert dann an einem fehlenden Trigger oder an falschen Werten. |

Für ein Oszilloskop ohne mitgeliefertes Profil kopieren Sie ein vorhandenes Profil in Ihren Profilordner, benennen die Datei um und passen ihre Befehle anhand des Programmierhandbuchs an. Oszilloskope von Siglent, Owon, Hantek, UNI-T und GW Instek lassen sich noch nicht beschreiben: Sie senden den Kurvenkopf als Binärblock, stellen den Daten Text voran oder verwenden ein eigenes Datenformat.

**Oszilloskop-Profildatei**

```json
{
  "kind": "oscilloscope",
  "name": "R&S RTB2000",
  "channels": 4,
  "reset": [ "*RST", "*OPC?", "*CLS" ],
  "probe": [ "PROB{channel}:SET:ATT:MAN {probe}" ],
  "configure": [
    "CHAN{channel}:STAT ON",
    "CHAN{channel}:COUP {coupling}",
    "CHAN{channel}:SCAL {verticalScale}",
    "TIM:SCAL {timeScale}",
    "TRIG:A:SOUR {triggerSource}",
    "TRIG:A:LEV{triggerSource|levelIndex}:VAL {triggerLevel}"
  ],
  "maps": {
    "coupling": { "DC": "DCL", "AC": "ACL" },
    "levelIndex": { "CH1": "1", "CH2": "2", "CH3": "3", "CH4": "4", "EXT": "5" }
  },
  "errorQuery": "SYST:ERR?",
  "arm": [ "*CLS", "SING", "*OPC" ],
  "armDelayMs": 100,
  "complete": { "query": "*ESR?", "mask": 1 },
  "stop": [ "STOP" ],
  "fetch": {
    "setup": [ "FORM REAL,32", "FORM:BORD LSBF" ],
    "header": { "query": "CHAN{channel}:DATA:HEAD?", "xStart": 0, "xStop": 1, "points": 2 },
    "data": "CHAN{channel}:DATA?",
    "format": "float32",
    "byteOrder": "little"
  }
}
```

(gekürzt; das mitgelieferte Profil enthält alle Einstellungen)

| Schlüssel | Beschreibung |
|-----------|--------------|
| `kind` / `name` / `channels` | `oscilloscope`, der Name, der im Geräte-Manager und in den Protokollen erscheint, und die Zahl der Eingangskanäle, die der Schritteditor anbietet. |
| `reset` | Wird einmal pro Testlauf vor dem ersten Oszilloskop-Schritt gesendet. So kann keine Einstellung am Oszilloskop (Bandbreitenbegrenzung, Invertierung, Mittelung …) das Ergebnis verfälschen. Ein Befehl, der auf `?` endet, z. B. `*OPC?`, wird abgefragt: ATLab wartet auf die Antwort, höchstens `resetTimeoutMs` lang (Standard 10000). |
| `probe` | Stellt den Tastkopffaktor eines Kanals ein; wird vor `configure` für den gemessenen Kanal und den Triggerkanal gesendet. `{probe}` ist der Faktor aus dem Geräte-Manager (`10` für 10:1), `{probeGain}` sein Kehrwert (`0.1`). Ohne diesen Eintrag bleibt der am Oszilloskop eingestellte Faktor erhalten – dann aber auch `reset` weglassen, denn ein Reset löscht ihn. |
| `configure` | Befehle, mit denen das Oszilloskop für einen Schritt eingestellt wird. |
| `maps` | Übersetzt die Werte des Schritts in die Begriffe des Oszilloskops. `{coupling}` verwendet die Zuordnung `coupling`, sofern vorhanden; `{triggerSource\|levelIndex}` verwendet die Zuordnung `levelIndex`. |
| `errorQuery` | Wird nach dem Einstellen und vor dem Auslesen so lange abgefragt, bis sie den Code `0` meldet. Bei einem Fehler bricht der Schritt mit der Meldung des Oszilloskops ab. Leer lassen, um die Prüfung zu überspringen. |
| `arm` / `armDelayMs` | Befehle, die eine Einzelaufnahme starten, und eine Wartezeit danach, bis das Oszilloskop für den Trigger bereit ist. |
| `complete` | Wird abgefragt, bis die Aufnahme fertig ist: `query` mit `mask` (Bittest der numerischen Antwort; mit `"inverted": true` fertig, sobald die Bits gelöscht sind, etwa ein Run-Bit) oder, mit `"mask": 0`, `text` (die Antwort enthält diesen Text). `pollIntervalMs` legt den Abfrageabstand fest. |
| `stop` | Wird gesendet, wenn kein Trigger kommt. |
| `fetch` | Auslesen: `setup`-Befehle, `header`-Abfrage mit den Positionen ihrer Felder, `data`-Abfrage (ein IEEE-488.2-Binärblock) sowie das Format der Abtastwerte `format` (`float32`, `int8`, `uint8`, `int16`, `uint16`) mit `byteOrder`. `header.separators` nennt die Zeichen zwischen den Feldern (Standard `,`). Ganzzahlige Rohformate werden mit den Header-Feldern `yIncrement`, `yOrigin` und `yReference` skaliert: (Rohwert − yReference) × yIncrement + yOrigin, mit `"yOriginInCounts": true` dagegen (Rohwert − yOrigin − yReference) × yIncrement. `timeoutMs` (Standard 20000) begrenzt das Auslesen langer Aufnahmen. |

Platzhalter in Befehlen: `{channel}`, `{coupling}`, `{verticalScale}`, `{verticalOffset}`, `{timeScale}`, `{timePosition}`, `{triggerSource}`, `{triggerSlope}`, `{triggerMode}`, `{triggerLevel}`, in `probe` zusätzlich `{probe}` und `{probeGain}`. Zahlen werden mit Dezimalpunkt geschrieben. `{-verticalOffset}`, `{-timePosition}` und `{-triggerLevel}` senden den negierten Wert – für Oszilloskope, die andersherum zählen. `{verticalPosition}` liefert den Offset als vertikale Position in Teilungen (−Offset ÷ V/Div), für Oszilloskope, die nur eine Positionseinstellung kennen.

> **Hinweis:** Die mitgelieferten Profile entstanden anhand der Programmierhandbücher und wurden nur gegen ein simuliertes Oszilloskop getestet. Prüfen Sie an Ihrem Gerät das Vorzeichen von Offset und Position. Lehnt Ihr Oszilloskop einen Befehl ab, zeigen die [Ergebnisdetails](08-building-test-sequences.md#ergebnisdetails) des fehlgeschlagenen Schritts, welcher es war; korrigieren Sie ihn dann in Ihrer Kopie des Profils.

### Verbindungsverwaltung

ATLab öffnet die Verbindung zu einem Gerät, sobald ein Schritt sie erstmals benötigt, und hält sie bis zum Ende des Laufs offen – auch wenn zwischendurch andere Geräte angesprochen werden. Neu verbunden wird nur, wenn sich die Gerätekonfiguration geändert hat. Am Ende jedes Testlaufs werden alle Geräte freigegeben. Teilen sich zwei Geräte denselben Port oder dieselbe Ressource, schließt das Öffnen des einen die Verbindung des anderen. TCP/IP-Geräte mit gleicher Adresse, aber unterschiedlichen Ports behalten jeweils ihre eigene Verbindung.

---

## Laufzeitvariablen

Laufzeitvariablen sind benannte Werte, die für die Dauer einer Sitzung bestehen. Verwenden Sie sie, um

- Befehle und Grenzwerte zu parametrieren (z. B. `{V_Supply}`),
- einen Messwert aus einem Schritt zu speichern und später wiederzuverwenden,
- abgeleitete Ergebnisse mit einem **Ausdruck**-Schritt zu berechnen.

| Spalte | Beschreibung |
|--------|--------------|
| **Variablenname** | Nur Buchstaben, Ziffern und `_`. Leerzeichen werden automatisch zu `_`, andere Zeichen werden entfernt. Jeder Name kann nur einmal vergeben werden; bei einem leeren oder bereits vergebenen Namen bleibt der bisherige bestehen. |
| **Initialwert** | Startwert der Variable. |

Variablen mit **+**/**−** oder über das Kontextmenü hinzufügen und entfernen.

Benennen Sie eine Variable um, übernehmen Schritte, die sie unter **Ergebnis einer Variable zuweisen** verwenden, den neuen Namen. Verweise wie `{Name}` in Befehlen, Grenzwerten und Ausdrücken müssen Sie von Hand anpassen; ein Schritt, der noch den alten Namen verwendet, stoppt den Test mit einem Ausführungsfehler.

**Lebensdauer der Werte**

- Beim Öffnen eines Projekts oder beim Bearbeiten der Tabelle Laufzeitvariablen werden alle Variablen auf ihre Initialwerte zurückgesetzt.
- Ein Schritt mit **Ergebnis einer Variable zuweisen** überschreibt den Wert während eines Laufs (siehe [Prüfsequenzen erstellen](08-building-test-sequences.md#erweiterte-einstellungen)).
- Während eines Laufs geschriebene Werte **bleiben für den nächsten Lauf erhalten**, bis das Projekt erneut geöffnet oder die Tabelle bearbeitet wird. Muss eine Variable bei jedem Lauf mit ihrem Initialwert beginnen, setzen Sie sie in einem frühen Schritt explizit (z. B. mit einem Ausdruck-Schritt, der eine Konstante zuweist).

Wie Variablen referenziert werden, erklärt [Befehle, Variablen & Ausdrücke](10-commands-variables-expressions.md).

---

## Projekteinstellungen

### Testausführungseinstellungen

| Einstellung | Beschreibung |
|-------------|--------------|
| **Seriennummer abfragen** | Vor **Testausführung starten** und **Dauertest starten** muss der Bediener eine Seriennummer eingeben. |
| **Testergebnis speichern** | Exportiert die Ergebnisse automatisch nach jedem abgeschlossenen Lauf. Nur verfügbar, wenn *Seriennummer abfragen* aktiv ist, da die Seriennummer Teil des Dateinamens ist. |
| **Immer / Nur wenn bestanden** | Nach jedem Lauf exportieren oder nur nach bestandenen Läufen. |
| **In Unterordner Pass / Fail sortieren** | Schreibt die Dateien bestandener Läufe in den Unterordner `Pass` und fehlgeschlagener Läufe in `Fail` im Ordner des jeweiligen Formats (siehe [Ordner](15-results-and-reports.md#ordner)). |
| **Testdaten exportieren (CSV)** | Schreibt eine tabulatorgetrennte Datendatei. |
| **Ergebnisdatei für Auswertung exportieren (JSON)** | Schreibt die Ergebnisse zusammen mit Metadaten zu Lauf, Projekt, Prüfling und Prüfmitteln für Auswerteprogramme (siehe [JSON-Ergebnisdatei](15-results-and-reports.md#json-ergebnisdatei)). |
| **Testbericht exportieren (PDF)** | Schreibt einen formatierten Testbericht. |
| **Oszilloskop-Kurven einfügen** | Unter *Testbericht exportieren (PDF)*: fügt dem Bericht die Kurve jedes [Oszilloskop](09-evaluation-sources.md#oszilloskop)-Schritts hinzu. Standardmäßig eingeschaltet. |
| **Fehlgeschlagene Schritte auf der Platine zeigen** | Unter *Testbericht exportieren (PDF)*: fügt dem Bericht ein Bild jedes fehlgeschlagenen Schritts auf der Platine hinzu (siehe [Testbericht](15-results-and-reports.md#pdf-testbericht)). Setzt eine Platine im Projekt voraus. |
| **Platinenlagen…** | Was die Platinenbilder im Bericht zeigen, siehe [Platinenbilder im Bericht](#platinenbilder-im-bericht). |
| **Ergebnisse in Datenbank speichern (SQLite)** | Unabhängig von den Dateiexporten: trägt jeden Lauf in eine einzige Datenbankdatei ein, auch bei **In Unterordner Pass / Fail sortieren**. Mit **…** unter der Checkbox wählen Sie eine vorhandene Datenbank oder geben einen Namen für eine neue ein. Verwenden Sie eine lokale Datei, keine Netzwerkfreigabe (siehe [Ergebnisdatenbank](15-results-and-reports.md#ergebnisdatenbank)). |
| **Ausgabeordner** | Erscheint unter jedem aktivierten Exportformat: der Ordner für die Dateien dieses Formats, z. B. die PDF-Berichte auf einer Netzwerkfreigabe und die JSON-Dateien in einem Ordner für die Auswertung. Jedes aktivierte Format braucht einen Ordner; mehrere Formate können denselben verwenden. Mit **…** auswählen. Wird bei Bedarf angelegt. |

Details zu den exportierten Dateien: [Testergebnisse & Berichte](15-results-and-reports.md).

#### Platinenbilder im Bericht

**Platinenlagen…** richtet die Platinenbilder fehlgeschlagener Schritte im PDF-Bericht ein:

- **Ansicht**: Bei **Automatisch** wird jeder Schritt von der Seite gezeigt, auf der das meiste Kupfer seiner Netze liegt. **Oben** oder **Unten** zeigt immer diese Seite.
- Die Lagenliste hat zwei Spalten: Lagen, die unter **Oben** angekreuzt sind, erscheinen in Bildern der Oberseite, Lagen unter **Unten** in Bildern der Unterseite. Mit den Pfeilen wird die Reihenfolge geändert (was oben in der Liste steht, wird zuoberst gezeichnet), mit dem Farbfeld die Farbe und mit dem Schieberegler die Deckkraft. Lagen der abgewandten Platinenseite werden gestrichelt gezeichnet.
- **Alle anzeigen** / **Alle ausblenden**, **Standarddarstellung** und **Standardreihenfolge** setzen die Liste zurück. **Als Standard speichern** verwendet diese Lagen für neue Projekte und für Projekte ohne eigene Auswahl; **Standard laden** übernimmt die als Standard gespeicherten Lagen.

Die Auswahl wird im Projekt gespeichert. Die Netze der Schritte werden in den Farben der [Platinenansicht](14-running-tests.md#platinenansicht) gezeichnet.

### Steuergeräte

| Einstellung | Beschreibung |
|-------------|--------------|
| **Steuermodul aktivieren** | Verbindet das USB-Steuermodul (Start-/Stopp-Tasten mit Status-LEDs). Siehe [Tests ausführen](14-running-tests.md#steuermodul). |

### Seriennummer-Validierung

Ist **Seriennummer-Validierung aktivieren** eingeschaltet, ist die Schaltfläche **Starten** im Seriennummer-Dialog nur aktiv, wenn die Eingabe alle nicht leeren Regeln erfüllt:

| Regel | Beispiel | Passt auf |
|-------|----------|-----------|
| **Länge** | `10` | genau 10 Zeichen (`0` oder leer = beliebig) |
| **Beginnt mit** | `PB-` | `PB-2026001` |
| **Endet mit** | `-A` | `…-A` |
| **Enthält** | `2026` | alles, was `2026` enthält |

Groß-/Kleinschreibung wird beachtet.

### Allgemeine Einstellungen

| Einstellung | Standard | Beschreibung |
|-------------|----------|--------------|
| **Standardtoleranz (%)** | 10 | Beim Eingeben eines Sollwerts werden Unter- und Obergrenze auf Sollwert −/+ diesen Prozentsatz gesetzt. Als Dezimaltrennzeichen gelten Komma und Punkt. |
| **Angezeigte Nachkommastellen** | 3 | Anzahl der angezeigten Nachkommastellen bei Messwerten. Nachgestellte Nullen entfallen. Es werden mehr Stellen angezeigt, wenn das Runden täuschen würde: Ein Wert knapp außerhalb eines Grenzwerts erscheint nicht als der Grenzwert und ein kleiner Wert nicht als `0`. |

---

## Platine und Netze

Hier werden die KiCad-Platine des Prüflings hinterlegt und das Netz, das an jedem Pin des prüflingsseitigen Steckers der Test-Hardware anliegt. Beides nutzt die [Platinenansicht](14-running-tests.md#platinenansicht) der Registerkarte Testausführung. Beides ist optional; ein Projekt ohne Platine funktioniert wie bisher.

| Element | Wirkung |
|---------|---------|
| **Platine** | Ordner-Schaltfläche: `.kicad_pcb`-Datei wählen (ab KiCad 6). Aktualisieren-Schaltfläche: erneut einlesen, z. B. nach einer Änderung in KiCad. ×-Schaltfläche: Platine aus dem Projekt entfernen; die Netze bleiben. |
| Statuszeile | Die geladene Platine mit Anzahl der Footprints und Netze, oder warum sie nicht gelesen werden konnte. |
| **Nadeladapter importieren…** | Übernimmt Platine, Netze und Positionen der Prüfnadeln aus einer Nadeladapter-Datei von [ATLab Fixture Designer](17-fixture-designer.md) (`.atlabfix`). Jeder Pin, an den eine Prüfnadel verdrahtet ist, bekommt das Netz ihres Pads. Anschließend fragt ATLab, ob die Netze auch als [Kanalbezeichnungen](#kanalbezeichnungen) übernommen werden sollen, nach denselben Regeln wie bei **Netznamen als Kanalbezeichnungen verwenden**. Ist diese Option eingeschaltet, entfällt die Frage. |
| **Netze löschen** | Entfernt Netze und Prüfnadeln aller Pins. |
| **Nur zugeordnete** | Listet nur Pins mit Netz. |
| Tabelle | Jeder Pin von J101 mit seiner Ressource (z. B. ist Pin `c7` `MEAS 7`) und seinem Netz. Das Netz eintippen oder aus den Vorschlägen wählen, die die Netze der Platine enthalten. Ein Netz, das es auf der Platine nicht gibt, ist mit *nicht auf der Platine* gekennzeichnet; Groß- und Kleinschreibung zählt. **Prüfnadeln** zeigt die Prüfnadeln eines importierten Nadeladapters am Pin. |

Die Platine wird mit einem Pfad relativ zur Projektdatei gespeichert, zusammen mit einer Prüfsumme der Datei. Ändert sich die Platinendatei später, etwa durch eine neue Revision mit anderen Netzen, weisen Statuszeile und Platinenansicht darauf hin. Dann die Netze der Pins prüfen, vor allem die mit *nicht auf der Platine* gekennzeichneten, und auf **Netze geprüft** klicken; die aktuelle Datei wird damit zur neuen Referenz.
