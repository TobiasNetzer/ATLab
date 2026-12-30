# 10. Befehle, Variablen & Ausdrücke

Befehlstexte in ATLab sind mehr als einfache Zeichenketten. In geschweiften Klammern können Sie Variablen einfügen, Binärdaten kodieren und Werte berechnen. Dieses Kapitel beschreibt die Syntax.

## Wo die Syntax gilt

| Ort | Variablen `{Name}` | Kodierungsblöcke `{enc:…}` | Ausdrücke `{expr:…}` |
|-----|:---:|:---:|:---:|
| Skriptbefehle | ✔ (Skript + Laufzeit) | ✔ | ✔ |
| Gerätebefehl | ✔ | ✔ | ✔ |
| Schnittstellenbefehl | ✔ | ✔ | ✔ |
| Externes Programm | ✔ | nur Textkodierungen | ✔ |
| Kommentar / Meldungstext | ✔ | nur Textkodierungen | ✔ |
| Unter-/Soll-/Obergrenze, Verzögerung | ✔ | – | ✔ |
| Auswertungsquelle Ausdruck | ✔ | – | das ganze Feld ist ein Ausdruck |
| Ausdruck anwenden | ✔ (auch `{sys.Value}`) | – | das ganze Feld ist ein Ausdruck |

## Variablen

Schreiben Sie einen Variablennamen in geschweifte Klammern:

```text
SOUR:VOLT {V_Supply}
```

Drei Arten von Variablen sind verfügbar:

1. **Skriptvariablen** (nur in Skripten) – im Skript definiert, Wert pro Schritt festgelegt.
2. **Laufzeitvariablen** – auf der Registerkarte Konfiguration definiert, überall verfügbar.
3. **Systemvariablen** – werden von ATLab während der Testausführung bereitgestellt, siehe unten.

Skriptvariablen werden zuerst ersetzt. Namen dürfen Buchstaben, Ziffern und `_` enthalten. Ein Verweis auf eine Variable, die es nicht gibt, ist ein Ausführungsfehler: **Der Test stoppt**, bevor der Schritt etwas sendet oder misst, und die Meldung nennt die Variable. Das gilt auch, wenn die unter *Ergebnis einer Variable zuweisen* gewählte Variable nicht mehr existiert. In Kommentaren bleibt der Verweis einfach als Text stehen.

Eine Variable kann auch Text enthalten: *Ergebnis einer Variable zuweisen* schreibt `Timeout`, `NACK`, `No signal`, `Pin mismatch` oder `Overflow`, wenn ein Schritt so endet. Eine solche oder eine leere Variable kann nicht verwendet werden, wo eine Zahl erwartet wird. In der Bewertungsquelle Ausdruck oder in einem Grenzwert, Sollwert oder einer Verzögerung ist das ein Ausführungsfehler und **der Test stoppt**, mit einer Meldung, die die Variable nennt, z. B. *Variable 'Reg' holds 'NACK', which is not a number.* Behandeln Sie diese Ergebnisse mit der Fehlgeschlagen-Aktion des Schritts, der sie erzeugt (z. B. *Wiederholen* oder *Springe zu*), bevor ein späterer Schritt die Variable verwendet.

Ein Messwert, der in einer Variable gespeichert ist, wird in Befehlen und in der Befehlszeile externer Programme immer mit Dezimalpunkt gesendet (`3.3`), unabhängig von der Spracheinstellung. Kommentare zeigen ihn im Format Ihres Systems, z. B. `3,3`. Werte, die Sie selbst in die Variablentabelle eintragen, werden unverändert verwendet. In einer Berechnung zählt eine Variable immer als ein Wert: Mit `Sum` = `10+5` ergibt `{Sum}*2` den Wert 30.

### Systemvariablen

Systemvariablen beginnen mit `sys.` und sind schreibgeschützt. Sie können überall verwendet werden, wo auch Laufzeitvariablen erlaubt sind, lassen sich aber nicht unter *Ergebnis einer Variable zuweisen* auswählen.

| Variable | Wert |
|----------|------|
| `{sys.SerialNumber}` | Beim Teststart eingegebene Seriennummer (`-`, falls keine) |
| `{sys.User}` | Bediener (angemeldeter Benutzername) |
| `{sys.ProjectName}` | Name des Projekts |
| `{sys.Year}` | Aktuelles Jahr, vierstellig, z. B. `2026` |
| `{sys.Month}` | Aktueller Monat, zweistellig, `01`–`12` |
| `{sys.Day}` | Aktueller Tag, zweistellig, `01`–`31` |
| `{sys.Hour}` | Aktuelle Stunde, zweistellig, `00`–`23` |
| `{sys.Minute}` | Aktuelle Minute, zweistellig, `00`–`59` |
| `{sys.Second}` | Aktuelle Sekunde, zweistellig, `00`–`59` |
| `{sys.ElapsedTime}` | Sekunden seit Teststart, z. B. `12.34` |
| `{sys.ModuleName}` | Name des Moduls des aktuellen Schritts |
| `{sys.StepNumber}` | Nummer des aktuellen Schritts innerhalb seines Moduls |
| `{sys.FailedSteps}` | Anzahl der bisher fehlgeschlagenen Schritte |
| `{sys.Value}` | Messwert des aktuellen Schritts, nur unter [Ausdruck anwenden](08-building-test-sequences.md#ausdruck-anwenden) |

Die Werte werden zu Beginn und am Ende jedes Schritts aktualisiert. `{sys.FailedSteps}` enthält den aktuellen Schritt daher noch nicht, solange er läuft (z. B. in seinem Pass/Fail-Kommentar).

Datums- und Zeitteile lassen sich zu jedem gewünschten Format kombinieren:

```text
{sys.Day}.{sys.Month}.{sys.Year} {sys.Hour}:{sys.Minute}
```

Beispiel – Seriennummer per UART an den Prüfling senden: `SN={sys.SerialNumber}{hex:0A}`

## Kodierungsblöcke

Ein Kodierungsblock hat die Form `{kodierung:inhalt}`. Der Inhalt darf selbst Variablen und weitere Blöcke enthalten, z. B. `{u8:{len:{Text}}}` für die Länge eines Textes als ein Byte. Blöcke funktionieren auch innerhalb von Anführungszeichen.

| Block | Ergebnis | Beispiel | Gesendet / erzeugt |
|-------|----------|----------|--------------------|
| `{hex:…}` | Rohbytes aus Hexadezimal. Bytes lassen sich durch Leerzeichen, `-` oder `0x` trennen; eine einzelne Ziffer ist ein Byte (`{hex:1 2}` → `0x01 0x02`). | `{hex:0A 1F}` | Bytes `0x0A 0x1F` |
| `{bin:…}` | Rohbytes aus Binärziffern (auf ganze Bytes aufgefüllt). | `{bin:10100101}` | Byte `0xA5` |
| `{ascii:…}` | Text unverändert, auch mit Leerzeichen. | `{ascii:ABC}` | `ABC` |
| `{upper:…}` | Text in Großbuchstaben. | `{upper:{Mode}}` | `DC` |
| `{lower:…}` | Text in Kleinbuchstaben. | `{lower:VOLT}` | `volt` |
| `{len:…}` | Länge des Texts. | `{len:HELLO}` | `5` |
| `{expr:…}` | Ergebnis eines arithmetischen Ausdrucks. | `{expr:{Range}*2}` | `200` |
| `{u16be:…}` usw. | Zahl als binärer Rohwert, siehe [Binäre Zahlen](#binäre-zahlen). | `{u16be:1000}` | Bytes `0x03 0xE8` |

Text außerhalb von Klammern wird als ASCII gesendet. Ein Zeichen, das es in ASCII nicht gibt, z. B. `°` oder `Ü`, ist ein Ausführungsfehler; senden Sie seine Bytes mit `{hex:…}`. Geschweifte Klammern, die weder Variable noch Block sind, gelten als normaler Text. JSON wie `{"on":true}` lässt sich also direkt senden. Ein unbekannter Blockname (`{hxe:0A}`) ist ein Ausführungsfehler.

Blöcke lassen sich beliebig kombinieren:

```text
WRITE{hex:00 FF}{Value}
```

Typische Anwendungen:

- Zeilenvorschub für ein Gerät anhängen, das ihn benötigt: `MEAS?{hex:0A}`
- Registeradresse und Wert über I²C senden: `{hex:10}{hex:{RegValue}}`
- Berechneten Wert in ein 16-Bit-Register schreiben: `{hex:10}{u16be:{Setpoint}*10}`

> Rohbyte-Blöcke (`hex`, `bin` und die Blöcke für binäre Zahlen) sind nur für Befehle an Geräte und Schnittstellen sinnvoll. In Befehlszeilen externer Programme, Kommentaren und Grenzwerten wird der Inhalt als Text eingefügt (bei binären Zahlen: die berechnete Zahl).

### Binäre Zahlen

Die Blöcke `{u8:…}`, `{i8:…}`, `{u16be:…}`, `{u16le:…}`, `{i16be:…}`, `{i16le:…}`, `{u32be:…}`, `{u32le:…}`, `{i32be:…}`, `{i32le:…}`, `{f32be:…}` und `{f32le:…}` wandeln eine Zahl in ihre binäre Rohdarstellung um:

| Teil | Bedeutung |
|------|-----------|
| `u` / `i` / `f` | vorzeichenlose Ganzzahl / vorzeichenbehaftete Ganzzahl (Zweierkomplement) / 32-Bit-Gleitkommazahl (IEEE 754) |
| `8` / `16` / `32` | Größe in Bit (1, 2 oder 4 Bytes); Gleitkommazahlen immer `32` |
| `be` / `le` | Bytereihenfolge: Big-Endian (höchstwertiges Byte zuerst) / Little-Endian. Ohne Suffix: Big-Endian. |

Der Inhalt wird wie ein [Ausdruck](#ausdrücke) ausgewertet und kann daher eine Zahl, eine Variable, ein Hex-Literal oder eine Berechnung sein. Ganzzahlen werden auf die nächste ganze Zahl gerundet; ein Wert außerhalb des Wertebereichs (z. B. `{u8:256}` oder `{u16be:-1}`) bricht den Schritt mit einem Ausführungsfehler ab.

| Block | Gesendete Bytes |
|-------|-----------------|
| `{u16be:1000}` | `0x03 0xE8` |
| `{u16le:1000}` | `0xE8 0x03` |
| `{i8:-1}` | `0xFF` |
| `{i16le:-300}` | `0xD4 0xFE` |
| `{u32be:0x12345678}` | `0x12 0x34 0x56 0x78` |
| `{u16be:{Setpoint}*10}` mit `Setpoint` = `100` | `0x03 0xE8` |
| `{f32be:3.3}` | `0x40 0x53 0x33 0x33` |

Das Gegenstück zum Lesen binärer Antworten ist `{byte:N}` / `{f32}` in der [Antwortverarbeitung](11-response-processing.md#zahlenextraktion).

## Ausdrücke

Ein Ausdrucksblock `{expr:…}` – oder das ganze Feld eines **Ausdruck**-Schritts bzw. von [Ausdruck anwenden](08-building-test-sequences.md#ausdruck-anwenden) – wird arithmetisch ausgewertet.

Operatoren, von der stärksten zur schwächsten Bindung – in derselben Reihenfolge wie in C# (und C, Java, JavaScript):

| Operator | Bedeutung |
|----------|-----------|
| `( )` | Klammerung |
| `-x` `+x` | Vorzeichen (unäres Minus / Plus) |
| `*` `/` `%` | Multiplikation, Division, Rest |
| `+` `-` | Addition, Subtraktion |
| `<<` `>>` | Bitverschiebung links/rechts um 0 bis 63 Bit (Ganzzahlen) |
| `&` | Bitweises UND (Ganzzahlen) |
| `^` | Bitweises XOR (Ganzzahlen) |
| `\|` | Bitweises ODER (Ganzzahlen) |

Operatoren derselben Stufe werden von links nach rechts ausgewertet. Beispielsweise ergibt `1 + 2 << 1` den Wert `(1 + 2) << 1 = 6` und `1 | 2 * 3` den Wert `1 | (2 * 3) = 7`. Klammern machen gemischte Bit-/Rechenausdrücke trotzdem leichter lesbar. Bitoperationen schneiden die Nachkommastellen ihrer Operanden ab.

Zahlen können dezimal (`3.3`), wissenschaftlich (`1.5e-3`) oder hexadezimal (`0x3F`) geschrieben werden. Sowohl `.` als auch `,` werden unabhängig von der eingestellten Sprache als Dezimaltrennzeichen akzeptiert (`1,5` und `1.5` ergeben beide 1,5).

Negative Zahlen funktionieren wie erwartet: `-5`, `2 * -3`, `-(1 + 2)` und `1 - -0.3` sind alle gültig. Das gilt auch für Variablen mit negativen Werten – enthält `{Offset}` den Wert `-0.3`, wird `1 + {Offset}` zu `1 + -0.3 = 0.7`.

Beispiele:

```text
{expr:{V_Out} / {V_In} * 100}       → Wirkungsgrad in %
{expr:({Raw} >> 4) & 0x0F}          → oberes Nibble eines Registers
{expr:{Count} + 1}                  → Inkrement (Ergebnis Count zuweisen)
{expr:{V_Meas} - {Offset}}          → Offset-Korrektur, auch mit negativem Offset
```

Das Ergebnis eines `{expr:…}`-Blocks wird mit höchstens 15 signifikanten Stellen eingesetzt, damit keine Gleitkomma-Ungenauigkeiten in Befehlen landen: `{expr:0.1+0.2}` ergibt `0.3`, nicht `0.30000000000000004`.

Lässt sich ein Block in einem Befehl nicht berechnen, z. B. wegen eines Tippfehlers, einer Variable ohne Zahl oder einer Division durch null, ist das ein Ausführungsfehler, und es wird nichts gesendet. Das gilt auch für Grenzwerte, Sollwert und Verzögerung sowie für einen ungültigen oder leeren Ausdruck in einem **Ausdruck**-Schritt. In einem Kommentar bleibt der Block als Text stehen; Ergebnisse erscheinen dort im Zahlenformat Ihres Systems.

## Einheiten und SI-Präfixe

Überall dort, wo ATLab eine von Ihnen eingegebene Zahl einliest (Grenzwerte, Sollwert, Verzögerung), werden folgende Suffixe akzeptiert:

| Suffix | Faktor |
|--------|--------|
| `p` | 10⁻¹² |
| `n` | 10⁻⁹ |
| `u`, `µ` | 10⁻⁶ |
| `m` | 10⁻³ |
| `k` | 10³ |
| `M` | 10⁶ |
| `G` | 10⁹ |

Die Einheit des Schritts darf der Zahl folgen (`4.7kOhm` bei Einheit `Ohm`). Bei der Verzögerung ist die Einheit immer Sekunden (`250ms`).

Messwerte werden mit dem passendsten Präfix angezeigt. Setzen Sie die Einheit in geschweifte Klammern (z. B. `{rpm}`), um Zahlen ohne Präfix anzuzeigen.

## Zusammenspiel

Ein Skriptbefehl

```text
CONF:VOLT:DC {Range},{expr:{Range}/1000}
```

mit der Skriptvariable `Range = 10` wird gesendet als:

```text
CONF:VOLT:DC 10,0.01
```

Ein Kommentar

```text
Gemessene Versorgung: {V_Supply} V. Bitte bestätigen, dass das Display denselben Wert zeigt.
```

wird dem Bediener mit dem aktuellen Wert von `V_Supply` angezeigt.
