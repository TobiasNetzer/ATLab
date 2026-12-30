# 18. Fehlerbehebung

## Das Ereignisprotokoll

Die meisten Probleme erklärt eine Meldung im **Ereignisprotokoll**. Öffnen Sie es mit der Info-Schaltfläche am linken Ende der Statusleiste. Die Meldungen sind nach Aktualität sortiert (neueste zuerst). Meldungen, die den **Protokolliergrad** aus den [Einstellungen](03-getting-started.md#einstellungen) erreichen, werden zusätzlich an die Protokolldatei angehängt:

- Windows: `%LOCALAPPDATA%\ATLab\events.log`
- Linux: `~/.local/share/ATLab/events.log`

Die Datei wächst mit der Zeit; Sie können sie löschen, während ATLab geschlossen ist. Fehlermeldungen im Schrittkontext beginnen mit *„Error in module '\<Name\>', step \<n\>: …“*. Die Meldungen selbst sind englisch.

## Start und Hardware

| Symptom | Ursache / Lösung |
|---------|------------------|
| Die Test-Hardware-Auswahl erscheint bei jedem Start | Die Test-Hardware wurde an der zuletzt verwendeten Schnittstelle nicht gefunden. USB-Kabel prüfen, die richtige Schnittstelle wählen und **Verbinden** klicken. |
| `Failed to connect to COMx` | Die Schnittstelle wird von einem anderen Programm verwendet oder (Linux) die Berechtigung fehlt – Benutzer zur Gruppe `dialout` hinzufügen. |
| `Initialization failed: …` | An der Schnittstelle antwortet ein Gerät, das kein Test Interface Adapter ist, oder dessen Firmware reagiert nicht. Schnittstelle prüfen und Adapter neu starten. |
| ATLab verbindet sich automatisch, ich möchte aber den Simulator | Test-Hardware vor dem Start von ATLab abziehen, dann **Simulator** wählen. |
| Statusleiste zeigt *Keine Test-Hardware verbunden* | ATLab läuft im Simulatormodus; Relais und Schnittstellen werden nicht wirklich geschaltet. Mit angeschlossener Test-Hardware neu starten. |

## Projekte öffnen

| Symptom | Ursache / Lösung |
|---------|------------------|
| Warnung *Der angeschlossenen Test-Hardware fehlen benötigte Kanäle* | Das Projekt wurde für Test-Hardware mit mehr Kanälen erstellt. Nicht speichern; mit der richtigen Hardware oder im Simulator öffnen. |
| Skripte fehlen in der Skriptauswahl | Der Skriptordner des Projekts existiert auf diesem Rechner nicht. ATLab legt dann an dieser Stelle einen leeren Ordner an (oder verwendet den Standardordner) und protokolliert eine Meldung. Auf der Registerkarte Skripte den richtigen Ordner wählen (**Skriptordner ändern**) und das Projekt speichern. Die Schritte behalten solange ihr Skript und ihre Variablenwerte. Ein Skriptordner im Projektordner vermeidet das Problem. |
| *Das Projekt '…' wurde für die Test-Hardware … entwickelt, angeschlossen ist aber ….* (bzw. *… aktiv ist aber ….* im Simulatormodus) | Das Projekt ist für eine andere Test-Hardware bestimmt, erkannt an ihrer Geräte-ID (siehe [Ziel-Test-Hardware](05-projects.md#ziel-test-hardware)). Diese Hardware anschließen oder ihren Simulator verwenden. |
| *Image not found* / *File not found* | Referenzierte Dateien wurden verschoben. Bilder und Anhänge im Projektordner ablegen, damit relative Pfade funktionieren. |

## Messgeräte

| Symptom | Ursache / Lösung |
|---------|------------------|
| Schritt zeigt `Timeout` | Keine (vollständige) Antwort innerhalb des Timeouts. Befehl prüfen (liefert er überhaupt etwas zurück?), **Timeout (ms)** erhöhen, Abschlusszeichen-/Framing-Einstellungen prüfen. Für serielle SCPI-Geräte **LF Terminated** verwenden. |
| *Target Device ID … not found* | Der Schritt verweist auf ein gelöschtes Gerät. Im Schritt erneut ein Gerät wählen. |
| *Device is required.* / *Script and Device are required.* | Im Schritt ist kein Zielgerät (oder Skript) gewählt. |
| *TCP connection error* / *Connection timed out.* | Falsche IP-Adresse/Port, Gerät nicht im Netzwerk, Firewall. Port 5025 ist der übliche SCPI-Socket-Port. |
| *VISA error: …* | NI-VISA nicht installiert, falscher Ressourcenstring oder Gerät in NI MAX nicht sichtbar. VISA gibt es nur unter Windows. |
| *Failed to convert result '…'* | Die Antwort ist keine reine Zahl. [Antwortverarbeitung](11-response-processing.md) aktivieren, um den Wert zu extrahieren. |
| *Response too short: …* | Die Antwort hat weniger Bytes als **Überspringen** + **Länge** der Antwortverarbeitung. Antwort unter *Empfangene Sequenz* prüfen: Eine abgeschnittene Antwort deutet auf Framing oder Timeout hin; andernfalls Überspringen/Länge korrigieren. |
| *Numeric extraction … failed …* | Der verarbeitete Teil hat nicht das erwartete Format (z. B. ein übrig gebliebenes Präfix oder zu wenige Bytes für `{byte:N}`). Überspringen/Länge so anpassen, dass nur die Zahl übrig bleibt, oder eine Prüfregel für die Bezeichnung vor die Extraktion setzen, z. B. `"Result=" {float}`. Siehe [Antwortverarbeitung](11-response-processing.md#zahl-hinter-einer-bezeichnung-lesen). |
| *Invalid mask …* | Die Meldung nennt den Teil der Maske, der nicht verstanden wurde, z. B. Text ohne Anführungszeichen oder Bytes mit Leerzeichen dazwischen. Siehe [Maskensyntax](11-response-processing.md#maskensyntax). |
| Antworten sind abgeschnitten | Serielles **Chunk**-Framing hat zu früh beendet; der Rest der Antwort wird vor dem nächsten Befehl verworfen. Auf **LF Terminated**, **CRLF Terminated** oder **Timeout Based** umstellen. |
| Antworten gehören zum vorherigen Befehl | Das Gerät antwortet langsamer als das **Timeout (ms)** des Schritts, und die verspätete Antwort kam erst nach dem Senden des nächsten Befehls an. Verspätete Antworten, die *vor* dem nächsten Befehl eintreffen, werden automatisch verworfen. **Timeout (ms)** für den langsamen Befehl erhöhen. |
| Gerät ignoriert Befehle über VISA-Socket | Abschlusszeichen explizit anhängen, z. B. `{hex:0A}`. |

## Testschritte

| Symptom | Ursache / Lösung |
|---------|------------------|
| *Matrix Channel is not available.* | Der Schritt verwendet einen Matrix-Kanal, den die angeschlossene Test-Hardware nicht hat. |
| *Interface not available* | Die Test-Hardware hat keine I²C-/UART-Schnittstelle, oder RS485 wurde gewählt (für Schritte nicht unterstützt). |
| Schritt zeigt `NACK`, *I²C write failed: NACK received.* | Falsche Adresse (7 Bit, 0–127), Prüfling nicht versorgt, fehlende Pull-ups oder falsche Frequenz. |
| *Variable '…' does not exist.* | Der Schritt verwendet eine Variable, die nicht in der Tabelle Laufzeitvariablen steht, etwa weil sie umbenannt oder gelöscht wurde oder wegen eines Tippfehlers. Den Namen im Schritt korrigieren oder die Variable anlegen. |
| *Failed to evaluate expression* | Syntaxfehler (z. B. fehlender Operand oder fehlende Klammer), ein nicht unterstütztes Zeichen wie `<` oder eine Variable mit Text statt Zahl (z. B. `Timeout` oder `NACK`; die Meldung nennt dann die Variable). |
| *The applied expression … does not use the measured value* | Der Ausdruck unter [Ausdruck anwenden](08-building-test-sequences.md#ausdruck-anwenden) muss `{sys.Value}` enthalten. |
| *Failed to resolve lower limit …* (oder upper limit, nominal value, delay) | Ein Grenzwert, Sollwert oder eine Verzögerung verwendet eine Variable, die keine Zahl ergibt, z. B. *Variable 'Reg' holds 'NACK', which is not a number.* Den fehlgeschlagenen Schritt, der die Variable geschrieben hat, mit seiner Fehlgeschlagen-Aktion behandeln. *The calculation divides by zero.* bedeutet, dass der Divisor 0 ist. |
| *Unknown block …*, *… cannot be calculated*, *… is not ASCII …* | Der Befehl enthält einen Tippfehler, eine Variable ohne Zahl oder ein Sonderzeichen. Es wurde nichts gesendet; siehe [Kapitel 10](10-commands-variables-expressions.md#kodierungsblöcke). |
| Grenzwerte haben sich nach Eingabe des Sollwerts geändert | Beabsichtigt: Die Grenzwerte werden aus der **Standardtoleranz** neu berechnet. Zuerst den Sollwert, dann die Grenzwerte eingeben. |
| Verzögerung ist viel länger als erwartet | Die Verzögerung ist in **Sekunden** angegeben. `500ms` für eine halbe Sekunde verwenden. |
| *Lower limit is greater than upper limit* | Grenzwerte korrigieren, typischerweise wenn sie aus Variablen berechnet werden. |
| *Step … tries to jump to a step that does not exist or belongs to a disabled module* | Das *Springe zu*-Ziel wurde gelöscht oder sein Modul ist deaktiviert (bzw. nicht Teil des Laufs, wenn nur ein Modul ausgeführt wird, z. B. beim Start ab dem ausgewählten Schritt). Ein neues Ziel wählen oder das Modul aktivieren. |
| Eine Laufzeitvariable hat einen unerwarteten Startwert | In einem Lauf zugewiesene Werte bleiben für den nächsten Lauf erhalten. Variable bei Bedarf in einem frühen Schritt zurücksetzen. |
| Externes Programm schlägt mit *Das System kann die angegebene Datei nicht finden* fehl | Der Befehl wird nicht über eine Shell ausgeführt. Eingebaute Befehle (`dir`, `echo`, …), Pipes und Batch-Dateien benötigen `cmd /c` (Windows) bzw. `bash -c "…"` (Linux) davor. |
| Skriptschritt schlägt fehl, obwohl der Messwert innerhalb der Grenzwerte liegt | Eine [Antwortprüfung](07-scripting.md#antwortprüfungen) des Skripts ist fehlgeschlagen. Doppelklick auf den Schritt zeigt in den [Ergebnisdetails](08-building-test-sequences.md#ergebnisdetails), welcher Befehl fehlgeschlagen ist und was er empfangen hat; derselbe Text steht im Ereignisprotokoll. Das Skript in der [Skriptausführung](07-scripting.md#skriptausführung) testen, um jede Antwort zu sehen. |

## Boundary Scan

| Symptom | Ursache / Lösung |
|---------|------------------|
| *The SEGGER J-Link library was not found* / *The FTDI D2XX library was not found* | Software der Probe installieren (siehe [Installation](02-installation.md#optional-treiber-für-jtag-probes)) oder die Bibliothek wie in der Meldung angegeben in den Programmordner von ATLab kopieren. Ein Neustart ist nicht nötig. |
| *The installed J-Link DLL is not supported* / *The installed FTDI driver is not supported* | Die gefundene Datei ist keine passende Probe-Bibliothek, z. B. eine 32-Bit-DLL oder eine andere Datei mit gleichem Namen. Durch die Bibliothek aus der aktuellen Hersteller-Software ersetzen. |
| *Could not open FTDI device* | Der Kanal wird von einem anderen Programm oder vom seriellen Treiber des Betriebssystems belegt. Das andere Programm schließen; unter Linux `ftdi_sio` entladen. |
| *TDO is stuck high* / *TDO is stuck low* | Keine Kette antwortet: JTAG-Kabel, Versorgung der Baugruppe und Referenzspannung der Probe prüfen. Bei FTDI-Adaptern mit Treibern **ADBUS-Wert**/**ADBUS-Richtung** so einstellen, dass die Treiber freigegeben sind. |
| Kettenerkennung schlägt fehl oder liefert wechselnde Ergebnisse | **TCK-Frequenz (kHz)** verringern, Kabel kürzen, Signalqualität von TCK prüfen. |
| *Found … device(s), the project expects …* | Andere Baugruppe, Bestückungsvariante oder ein Baustein fehlt in der Kette. Die Konfiguration bleibt erhalten. Ist die Baugruppe richtig und das Projekt veraltet, **Erkannte Kette übernehmen** verwenden. |
| *Device … instruction length unknown* | Ein Baustein hat keine BSDL-Datei und seine Befehlslänge lässt sich nicht berechnen. BSDL-Datei zuordnen oder **Befehlslänge** von Hand eintragen. |
| *Instruction register is … bits, the devices add up to … bits* | Die Befehlslängen der Bausteine ergeben nicht die erkannte Gesamtlänge. Prüfen, ob jede BSDL-Datei zum richtigen Baustein an der richtigen Position der Kette gehört. |
| IDCODE rot dargestellt | Der IDCODE des Bausteins passt nicht zu seiner BSDL-Datei – falsche Datei, andere Bausteinvariante oder Bausteine in der Kette vertauscht. |
| Schritt schlägt fehl mit *Boundary scan chain: …* | Die Baugruppe im Prüfadapter hat nicht die Kette, für die das Projekt eingerichtet ist (falsche Baugruppe, Baustein ohne Versorgung, Kette unterbrochen). Die Meldung nennt die Abweichung wie die Statuszeile der Registerkarte Boundary Scan. |
| *The scan chain does not respond as expected* | Die Kette war zunächst in Ordnung, ist es aber nicht mehr: Ein Baustein hat seine Versorgung verloren oder wurde zurückgesetzt, oder die JTAG-Verbindung ist unterbrochen. Prüfen, ob ein Relais des Schritts die Versorgung schaltet, und die Kontakte des Prüfadapters prüfen. Der nächste Schritt mit Boundary Scan verbindet neu. |
| *… share an output enable* | Der Baustein schaltet diese Pins gemeinsam; einer kann nicht getrieben werden, während der andere freigegeben ist. Beide treiben oder einen anderen Pin verwenden. |
| *… cannot be driven* / *cannot be read* / *cannot be switched to Z* | Die Boundary-Zelle des Pins unterstützt die Aktion nicht, z. B. ein reiner Eingang oder ein Ausgang ohne Steuerzelle. |
| Getriebener Ausgang zeigt sich nicht an einem anderen Pin | Andere Treiber am Netz (Baustein im Normalbetrieb, Pull-Widerstände) oder die Pins sind nicht verbunden. Alle Bausteine am Netz in EXTEST oder SAMPLE schalten und den Schaltplan prüfen. |
| *SCL is held low* | Ein I²C-Baustein nutzt Clock-Stretching (nicht unterstützt) oder SCL ist kurzgeschlossen bzw. hat keinen Pull-up. |
| *SDA is held low before the start* | SDA hat einen Kurzschluss nach GND oder keinen Pull-up, oder ein Baustein hängt in einer abgebrochenen Übertragung fest. Seine Versorgung aus- und wieder einschalten. |
| *No ACK from 0x… for address …* | Falsche I²C-Adresse, Baustein ohne Versorgung, fehlende Pull-ups an SCL/SDA oder SCL/SDA in der Buseinrichtung vertauscht. |
| Programmier-Software kann den J-Link nicht öffnen | Der Test belegt die Probe noch. Im Schritt **Externes Programm** die Pins und den Testmodus aus dem Bereich **Boundary Scan** entfernen; ohne sie gibt der Schritt die Probe frei. Nach Einzelschritten **Stopp** drücken. |

## Ergebnisse und Berichte

| Symptom | Ursache / Lösung |
|---------|------------------|
| Es werden keine Dateien exportiert | Prüfen, ob **Seriennummer abfragen**, **Testergebnis speichern** und mindestens ein Exportformat aktiv sind, jedes aktive Format einen **Ausgabeordner** hat, der Lauf mit **Testausführung starten** begonnen wurde und mit bestanden oder fehlgeschlagen endete (nicht abgebrochen). Bei *Nur wenn bestanden* werden fehlgeschlagene Läufe nicht exportiert. |
| CSV öffnet sich in einer einzigen Spalte | Die Datei ist tabulatorgetrennt. Beim Import *Tabulator* als Trennzeichen wählen. |
| Berichterzeugung ist langsam | Ein Gerät mit *In Testbericht aufnehmen* antwortet nicht auf seine Identifikationsabfrage. Gerät einschalten oder Option abwählen. |
| Gerät zeigt `-` unter Prüfmittel | Keine Identifikationsabfrage konfiguriert oder keine Antwort. |

## ATLab Analyzer

| Symptom | Ursache / Lösung |
|---------|------------------|
| ATLab oder der Analyzer startet nach der Installation nicht | Die **.NET 11 Runtime** (x64) fehlt. Installieren unter <https://dotnet.microsoft.com/download/dotnet/11.0>. |
| Dateien werden als übersprungen gemeldet | Auf **… Datei(en) übersprungen** klicken, um den Grund zu sehen. Häufig: andere JSON-Dateien im Ordner (*Not an ATLab test result file*), Datenbanken anderer Programme (*not an ATLab result database*), beschädigte Dateien oder Dateien einer neueren ATLab-Version (*Format version … is newer than the supported version*) — den Analyzer aktualisieren. |
| Es erscheinen keine Läufe | Prüfen, ob ATLab Ergebnisse für die Auswertung speichert (**Ergebnisdatei für Auswertung exportieren (JSON)** oder **Ergebnisse in Datenbank speichern (SQLite)**), und die Filter mit der Trichter-Schaltfläche zurücksetzen. |
| Histogramm und Trend zeigen *Keine Messwerte* | Der Schritt liefert keinen Zahlenwert (z. B. eine Kommunikationsprüfung) oder nur Timeout/NACK/No signal/Pin mismatch. Seine Bestanden/Fehlgeschlagen-Zahlen stehen trotzdem in der Tabelle. |
| Cp und Cpk sind leer | Der Schritt hat weniger als zwei Werte, keine Streuung oder gleiche Unter- und Obergrenze (eine Gut/Schlecht-Prüfung). |

## ATLab Fixture Designer

| Symptom | Ursache / Lösung |
|---------|------------------|
| *… wurde mit KiCad 5 oder älter gespeichert* | Die Platine in einer aktuellen KiCad-Version öffnen und erneut speichern. |
| *Platine nicht gefunden* beim Öffnen eines Nadeladapters | Die Platinendatei wurde verschoben oder umbenannt. Sie am neuen Ort auswählen; den Nadeladapter speichern, damit der neue Pfad erhalten bleibt. |
| Eine Prüfnadel wird als *gibt es auf der Platine nicht mehr* gemeldet | Der Footprint wurde in KiCad umbenannt oder gelöscht. Die Prüfnadel entfernen und auf dem neuen Pad hinzufügen. |
| *Von Lötstopplack bedeckt* | Das Pad hat auf der Seite der Prüfnadel keine Öffnung im Lötstopplack. Die Öffnung in KiCad anlegen (z. B. `F.Mask`/`B.Mask` beim Pad ergänzen) oder von der anderen Seite kontaktieren. |
| Pads liegen auf der falschen Seite | In der Ansicht **Unten** ist die Platine gespiegelt, wie von unten gesehen. Zum Vergleich mit KiCad auf **Oben** umschalten. |
| **Exportieren…** meldet, dass sich die Platten so nicht fertigen lassen | Bohrungen überschneiden sich, liegen zu nah am Plattenrand oder an einem Ausschnitt oder über dem Rand einer Tasche. Die Registerkarte Prüfungen nennt die Probleme. Abstände der Prüfnadeln, ihre Typen oder die Stifte korrigieren (siehe Prüfungen) oder den Plattenumriss vergrößern. |
| Die Platten über der Platine erscheinen in der CAM-Software gespiegelt | Beabsichtigt: Jede Plattendatei zeigt ihre Platte von der der Platine zugewandten Seite, die Kontaktträgerplatte oben und die Niederhalterplatte also von unten. In der CAM-Software spiegeln, wenn sie von der anderen Seite bearbeitet werden. |
| Ein Fangstift bleibt nicht, wo er gesetzt wird | Fangstifte springen in die nächste Bohrung der Platine. Auf oder neben eine Bohrung klicken; ohne Bohrung in der Nähe wird kein Stift gesetzt. |
| Der Export als **3D-Druck (STEP)** meldet, dass kein Teil dafür markiert ist | Auf der Registerkarte Mechanik beim Typ mindestens eines gesetzten Stifts oder Niederhalters **In 3D-Druck aufnehmen** ankreuzen. |
| Der Umriss aus einer DXF- oder SVG-Datei wird nicht verwendet | Nur geschlossene Konturen zählen. Die Zeile unter den Umriss-Einstellungen nennt, was nicht verwendet wurde, z. B. Linien, die zu keiner geschlossenen Form gehören, oder Linien, die sich kreuzen. Die Kontur im CAD-Programm schließen und sich kreuzende Linien am Kreuzungspunkt teilen. |
| Viele Warnungen *auf oder nahe an einem Bauteil* | Der Freiraum des Nadeltyps ist größer als der Platz auf der Platine. Den Wert mit dem Datenblatt der Prüfnadel abgleichen oder die Testpunkte in KiCad verschieben. |

## Steuermodul

| Symptom | Ursache / Lösung |
|---------|------------------|
| *No control module connected.* | Modul war beim Aktivieren der Option nicht eingesteckt. Einstecken und **Steuermodul aktivieren** aus- und wieder einschalten. |
| *Lost connection to control module.* | Das Modul wurde abgezogen. Wieder anschließen und die Option umschalten. |

## Persönliche Einstellungen zurücksetzen

Fensterposition, Design, Sprache, die Einstellung *Nur Simulation*, das Passwort für den Entwicklungsmodus, letzte Schnittstelle und letztes Projekt werden in `settings.json` gespeichert (siehe [Dateiablage](19-reference.md#dateiablage)). ATLab schließen und die Datei löschen, um zu den Standardwerten zurückzukehren; dabei wird auch das Passwort für den Entwicklungsmodus entfernt. Projekte und Skripte sind davon nicht betroffen.

Ist `settings.json` beschädigt, startet ATLab mit den Standardwerten, vermerkt das im Ereignisprotokoll und behält die beschädigte Datei als `settings.damaged.json` im selben Ordner.

Ist nur das Passwort für den Entwicklungsmodus vergessen, stattdessen `IsDevelopmentModePasswordEnabled` in `settings.json` auf `false` setzen (siehe [settings.json](19-reference.md#settingsjson)).
