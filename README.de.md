# Korwerk DoorSense

[English](README.md) · [Versionshinweise](RELEASE.md) · [MIT](LICENSE)

Geh direkt auf deine selbst gebaute Tür zu und schau sie an. DoorSense kann sie schon öffnen, bevor der Hinweis für **E** erscheint. Standardmäßig öffnen große Türen aus bis zu 3,4 Metern, kleine Türen und freigeschaltete Bewässerungsschleusen aus bis zu 2,8 Metern. Beim riesigen Gittertor und beim runden Riesentor steigt die Reichweite mit deinem Lauftempo auf höchstens 6 Meter. Wenn der Durchgang frei ist, schließt sich die Tür wieder.

DoorSense ist eine inoffizielle Community-Mod von Korwerk für Enshrouded. Sie läuft auf dem Windows-Dedicated-Server. Spieler brauchen weder Kiln noch eine Mod. Keen Games ist an diesem Projekt nicht beteiligt.

## Installation

Beide Pakete von **DoorSense 0.6.0** setzen mindestens Mod-API 0.2.79 voraus. Die Serverkonfiguration haben wir mit 0.5.0-alpha.1 und [Kiln 33.37](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.37) im Trockenlauf geprüft. Der Mehrspielerbetrieb ist ungeprüft. Probiere den Wechsel zuerst auf einer Testkopie aus. Sichere neben der Welt auch `enshrouded_server.json` sowie `kiln/config/`, `kiln/mods/` und `kiln/data/`. Die Türmodi gehören zum jeweiligen Weltstand.

1. Stoppe den leeren Testserver. Sichere Welt, Konfiguration und Mods. Installiere auf dem Server die passende Laufzeitumgebung nach der [Kiln-Anleitung](https://frostdev.io/kiln/wiki/servers).
2. Vergleiche die SHA-256 des ZIPs mit der veröffentlichten Prüfsumme. Entpacke das ZIP einmal und lege die geschlossene Datei mit der Endung `.kiln` in `kiln/mods/`. Entferne vorher ältere Versionen und andere Türmods.
3. Starte den Server für einen Trockenlauf mit der Umgebungsvariable `DOORSENSE_DRY_RUN=1`. Geh auf eine geschlossene Tür zu und dann einige Meter zurück. Im Serverlog solltest du „würde öffnen“ und „würde schließen“ lesen. Die Tür bleibt zu. Kiln führt die Zuordnung zur Welt auch im Trockenlauf fort. Ersetzt du eine Tür, verfällt ihr alter Modus.
4. Stoppe den leeren Server, entferne die Variable und starte ihn erneut. Suche im Log nach „Automatik aktiv“. Geh durch die Tür und einige Meter weiter. Probiere auch die Handbedienung mit **E** aus.

## Abstände und Schließzeit auf dem Server

Nach dem ersten Start findest du im Kiln-Launcher bei den Konfigurationen deines Servers `korwerk-doorsense-server`. Für das Formular erzeugt [Kiln](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.37/docs/kiln/config.md) ein Schema. Du kannst auch direkt `kiln/config/korwerk-doorsense-server.json` bearbeiten. Bei einem eigenen Profil gilt dessen Konfigurationsordner. Schreib Dezimalzahlen in der Datei mit Punkt. Die Werte gelten für alle Spieler.

| Feld | Wirkung | Standard | Bereich |
| --- | --- | ---: | ---: |
| `openRadius` | Spieler an normalen Türen | 2,8 m | 1–6 m |
| `largeOpenRadius` | Große Türen und Grundreichweite für Riesentore | 3,4 m | 1–6 m |
| `hugeOpenRadius` | Maximaler Vorlauf beim Zulaufen auf Riesentore | 6 m | 1–6 m |
| `residentOpenRadius` | Automatisches Öffnen für NPCs und zahme Tiere | 2,2 m | 1–6 m |
| `closeRadius` | Dieser Umkreis muss zum Schließen frei sein | 3 m | 1,5–10 m |
| `closeDelaySeconds` | Wartezeit bei freiem Durchgang | 1 s | 0,25–30 s |

Wähle die Öffnungsradien so, dass `openRadius ≤ largeOpenRadius ≤ hugeOpenRadius` gilt. Der Schließradius muss größer als `openRadius` und `residentOpenRadius` sein. Große Türen und Riesentore dürfen früher öffnen. Schließt sich ein Tor schon beim Zulaufen, erhöhe den Schließradius oder die Wartezeit.

Kiln lädt die Datei im Betrieb neu und begrenzt Zahlen auf den zulässigen Bereich. Bei widersprüchlichen Radien behält DoorSense den letzten gültigen Satz bei. Beim Start gelten dann die Standardwerte. Im Serverlog stehen die aktiven Werte. Eine Änderung oder die Rückkehr in den Durchgang startet die Wartezeit neu, sobald der Bereich frei ist. DoorSense rundet auf volle Spielticks auf (60 pro Sekunde).

Für zwei Sekunden Wartezeit setze `"closeDelaySeconds": 2`. Um alle Werte zurückzusetzen, verschiebe die Datei bei gestopptem Server aus dem Konfigurationsordner. Beim nächsten Start erstellt Kiln sie neu. Die gespeicherten Türmodi bleiben erhalten.

## Türmodus auswählen

Du brauchst Baurecht und aktivierten Textchat. Bleib in Sichtweite und höchstens vier Meter von der Tür entfernt. Die Modi regeln, wer eine geschlossene Tür automatisch öffnet. **E** funktioniert weiter. Wildtiere und Gegner lösen die Automatik nie aus.

| Modus | Wer öffnet automatisch? |
| --- | --- |
| `players` | Nur Spieler. Das ist die Voreinstellung für alle unterstützten Türen außer Bewässerungsschleusen. |
| `all` | Diese Spieler und die Überlebenden der Basis, einschließlich Handwerkern |
| `barn` | Spieler und zahme Tiere dieser Basis. Vorbeilaufende NPCs lösen die Automatik nicht aus. |
| `animals` | Spieler, Überlebende und [zahme Tiere](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/docs/kiln/services/animals.md), deren Zuhause in dieser Basis liegt |
| `survivors` | Nur die Überlebenden der Basis |
| `manual` | Niemand |

Mit **DoorSense Keys** kannst du Türen ohne Unterbrechung bauen. Um eine Tür einzustellen, nimm den Bauhammer und ziele bis zur Auswahl auf die Tür. Die Anzeige folgt deiner Tastenbelegung.

- **Strg+F7** wechselt mit jedem Druck zum nächsten Modus. Auf „Manuell“ folgen „Nur Spieler“, „Spieler + NPCs“, „Spieler + zahme Tiere“ und „Spieler + NPCs + zahme Tiere“. Danach beginnt die Reihe von vorn.
- **Strg+F8** öffnet die Details. Unter „Diese Tür“ kannst du auch „Nur NPCs“ wählen. Von dort führt die Schnellwahl zu „Manuell“. Mit **Esc** schließt du das Fenster ohne Änderung.
- Unter „Neue Türen“ wählst du deine persönliche Bauvorgabe oder schaltest sie aus. Hältst du eine Tür oder zielst mit dem Hammer auf keine bearbeitbare Tür, öffnet **Strg+F8** direkt die Bauvorgabe.

Beide **Bewässerungsschleusen** beginnen im Modus „Manuell“. Die Bauvorgabe gilt für sie nicht. Willst du eine Schleuse automatisieren, ziele mit dem Bauhammer auf sie und drücke **Strg+F7** für „Nur Spieler“ oder wähle mit **Strg+F8** den Modus unter „Diese Tür“.

Ohne das Zusatzpaket siehst du die Auswahl nach dem Setzen einer Tür oder beim Zielen mit dem Bauhammer im Chat. Mit [Kiln-Chat](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/docs/kiln/services/chat.md) kannst du einen Modus anklicken. Ohne Kiln tippst du den angezeigten Befehl mit der Nummer und einem Modus ein, etwa `/ds pick 7 all`. Mit `/ds door` rufst du die Auswahl am Hammerziel erneut auf. Jede Türauswahl gilt einmal und höchstens 30 Sekunden. Die nächste ersetzt die vorige.

Mit `/ds build manual` stellst du alle Türen, die du jetzt baust, auf Handbetrieb. Du kannst jeden Modus einsetzen. Mit `/ds build off` kehrst du zur Einzelwahl zurück. Die Vorgabe gilt nur für dich. Wechselst du auf einen anderen Gegenstand oder einen leeren Platz, hast du zwei Sekunden Zeit, wieder Hammer oder Tür zu wählen. Danach oder beim Verlassen des Servers endet die Vorgabe. Den Modus der einzelnen Tür speichert Kiln [mit der Welt](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/docs/kiln/services/saves.md). Prüfe ihn nach einem Ersatzbau erneut.

## Bauen, Schleichen und Aufbrechen

**Bauhammer.** Zielst du auf eine Tür, die du bearbeiten darfst, pausiert dort das automatische Öffnen und Schließen. Andere Türen reagieren weiter. Zum Durchgehen kannst du wegzielen oder **E** drücken. Auch das Abbauen bleibt möglich. Der Server prüft das Abbauziel und ersatzweise das Interaktionsziel. Für Abstand und Sicht zählt deine Figur. Eine getrennte Position und Sichtlinie der Baukamera kann die Mod nicht verlässlich prüfen.

**`/ds sneak`** schaltet die Schleichoption für dich bis zum Verlassen des Servers ein oder wieder aus. Auch Gäste können sie nutzen. Bei „sneak on“ löst du im Schleichen keine Öffnung aus. Andere Figuren können die Tür weiterhin öffnen. Solange du in der Schwelle stehst, hältst du sie offen.

**`/ds close`** überspringt einmal die Wartezeit für freie Türen deiner aktuellen Basis. Du brauchst dort Baurecht. Der Befehl gilt nur für bestätigte automatische Öffnungen. Von Hand geöffnete Türen, der Modus „Manuell“, geschützte Türen und unklare Durchgänge bleiben ausgenommen. Eine belegte Tür folgt nach dem Weggehen wieder ihrer normalen Wartezeit.

Kiln zählt überlappende Altarbereiche als eine Basis. Die Doppeltür aus borealem Holz hat einen gemeinsamen Zustand für beide Flügel. Zwei einzeln gebaute Türen bleiben unabhängig.

## Anzeige und Tasten

`/ds` zeigt deine Einstellungen an. `/ds display` schaltet die automatischen Hinweise um, `/ds keys` die Verarbeitung der Tastenkürzel. Mit Kiln findest du diese Einstellungen und die Bauvorgabe unter **Server → DoorSense**.

Für Tastenkürzel installierst du auf deinem Client zusätzlich Kiln und [DoorSense Keys](#doorsense-keys-auf-dem-client). Unter **Tastenbelegung → DoorSense** kannst du die Tasten ändern oder entfernen. **Strg+F9** schaltet die Hinweise um. Zum Entfernen bei beendetem Spiel nur das Tastenpaket aus dem Profil oder dem Spielordner nehmen.

## Welche Türen reagieren?

DoorSense erkennt in deiner Bauzone auch runde Türen, Gartentore und Doppeltüren. Schlösser, Geheimtüren und erkannte Schaltungen sind ausgenommen.

Für das frühe Öffnen müssen Blick und Laufweg auf dieselbe sichtbare Tür zeigen. Wenn du kurz davor abbiegst, kann sie schon offen sein. Hat das Spiel bereits ein Ziel für **E** gewählt, hat dieses Ziel Vorrang. Bei Schwingtüren wählt DoorSense die Öffnungsrichtung danach, von welcher Seite du kommst. Zum Schließen darfst du schon um die Ecke gegangen sein.

Bei „Nur Spieler“ und „Spieler + zahme Tiere“ hindert DoorSense auch die Bewohner deiner Basis daran, die Tür selbst zu öffnen. Liegt das Bett hinter der Tür, braucht der Bewohner einen anderen Zugang.

In den drei Modi mit NPCs dürfen Bewohner die Tür selbst öffnen. Erkennt DoorSense die Öffnung eindeutig, schließt die Mod hinter ihnen. Bei „Manuell“ startet DoorSense keinen neuen automatischen Durchgang. Hat die Mod die Tür vor dem Wechsel geöffnet, kann sie die Tür noch einmal schließen.

Mit den Standardwerten bleibt die Tür offen, solange sich Figuren oder Tiere im Umkreis von drei Metern aufhalten. Ist der Bereich etwa eine Sekunde lang frei, schließt DoorSense die Tür. Wenn unklar ist, wer sie geöffnet hat oder in welchem Zustand sie ist, kann sie offen bleiben.

Öffnest du die Tür selbst mit **E**, lässt DoorSense sie offen. Wenn du selbst schließt, verlasse den Bereich, bevor du dich erneut näherst. Registrierte Schutzzonen oder Schutzobjekte können die Automatik in der ganzen Welt ausschalten. Vermeide andere Mods, die Türen steuern oder die Benutzung einschränken.

## Aktualisieren oder entfernen

### DoorSense Keys auf dem Client

Bis einschließlich 0.5.0-alpha.1 fehlt Keys die GitHub-Updatequelle. Wechsle einmal von Hand. Wer keine Tastenkürzel braucht, kann Keys weglassen.

1. Beende das Spiel. Sichere die bisherige Keys-Datei außerhalb von `kiln/mods/` oder notiere dir die bisherige Profilversion und behalte das alte ZIP.
2. Lade unter [GitHub Releases](https://github.com/Korwerk-Mods/enshrouded-doorsense/releases) das **Keys-ZIP** ab `korwerk-doorsense-keys-0.5.0-alpha.2.zip` herunter. Vergleiche die SHA-256 mit `SHA256SUMS`.
3. Für Updatehinweise entferne die alte Kopie aus dem Spielordner und importiere das ZIP im Launcher über **Spielen → Hinzufügen**. Wähle im gewünschten Profil die neue Keys-Version aus. Wenn du beim Spielordner bleibst, entpacke das ZIP einmal und ersetze die bisherige `.kiln` in `kiln/mods/`. Nutze nur eine der beiden Installationsarten.
4. Prüfe nach dem Start in `kiln/logs/kiln.log`, dass `korwerk-doorsense-keys` genau einmal mit der gewählten Version lädt.

Für den Rückweg beende das Spiel. Wähle die vorige Profilversion oder importiere das alte ZIP erneut. Kam Keys vorher aus dem Spielordner, entferne die neue Kopie aus dem Profil oder dem Ordner und lege die gesicherte Datei zurück.

Bei der [Updatesuche in Kiln 33.37](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.37/docs/kiln/modding/updates.md) zählt die neueste Version in der Bibliothek. Eine Datei allein im Spielordner erfasst die Suche nicht. Auch die [Serveransicht](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.37/launcher/src/pages/servers/serverModUpdates.ts) braucht einen passenden Bibliothekseintrag. Eine selbst gewählte Quelle oder eine Installation aus dem Nexus-Katalog hat Vorrang vor den Angaben im Paket. Ein GitHub-Hinweis öffnet die Downloadseite. Das Updatebanner für Kiln selbst betrifft Launcher und Laufzeit.

### DoorSense auf dem Server

Verwende das ZIP ohne `-keys` im Namen. Im Serverlog muss nach dem Wechsel `korwerk-doorsense` mit der gewählten Version laden.

Unter [GitHub Releases](https://github.com/Korwerk-Mods/enshrouded-doorsense/releases) findest du die Versionen und ihre Prüfsummen. Stoppe zuerst den leeren Server und warte, bis er alle Daten gespeichert hat. Sichere dann Welt, Konfiguration, Mods und Kiln-Daten gemeinsam. Tausche die Datei aus und wiederhole nach dem Neustart die Kontrolle. Entferne den Prototyp `indy-door` von Hand, weil er eine andere Mod-ID hat.

Zum Deinstallieren entfernst du DoorSense bei gestopptem Server. Prüfe nach Neustart und Beitritt die Handbedienung. Für einen Rückwechsel installierst du die letzte passende Version und spielst bei Bedarf die zugehörige Sicherung ein.

Gib bei einer [Fehlermeldung](https://github.com/Korwerk-Mods/enshrouded-doorsense/issues) die Versionen von Spiel, Kiln und Mod an. Beschreibe Türtyp, weitere Mods und die Schritte zum Nachstellen. Lass persönliche Daten und Rohlogs weg.

## Selbst bauen

Du brauchst Linux x64 mit .NET SDK 10.0.405, Bash, curl, jq, unzip, diffutils und coreutils. Führe hier `bash build.sh` aus. Das Skript prüft die Downloads von [Kiln 33.37](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.37) und stellt die Abhängigkeiten anhand der NuGet-Lockdateien wieder her. Es testet beide Betriebsarten und prüft die Manifeste, das Türprogramm und die Archive in `.local/dist/`.

Mit Python 3 und `bash coverage.sh` kannst du anschließend die Testabdeckung messen. Die Cobertura-Berichte liegen getrennt nach Normalbetrieb (`0`) und Trockenlauf (`1`) unter `.local/coverage.*/`. Die Werte für `DoorSense` gelten nur für die Servermod. Das TestKit führt das Weltprogramm nicht aus.
