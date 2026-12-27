# DoorSense – Smart Automatic Doors

## 0.6.0 · English

The construction hammer now pauses only the door you target. Use `/ds sneak` to walk past doors while crouching without opening them. With build rights, `/ds close` skips the wait for clear, automatically opened doors in your base. Doors opened by hand stay open.

Both commands work in chat without Keys. Restart the empty server after replacing the mod so Kiln loads the new world program declaration. See [installation and limits](README.md#building-sneaking-and-leaving-your-base).

## 0.6.0 · Deutsch

Mit dem Bauhammer pausierst du nur die Tür, auf die du zielst. Mit `/ds sneak` kannst du an Türen vorbeischleichen, ohne sie zu öffnen. Hast du Baurecht, überspringt `/ds close` die Wartezeit für freie, automatisch geöffnete Türen deiner Basis. Von Hand geöffnete Türen bleiben offen.

Beide Befehle funktionieren im Chat ohne Keys. Starte den leeren Server nach dem Austausch der Mod neu, damit Kiln die geänderten Zugriffe auf die Spielwelt übernimmt. Die [Anleitung](README.de.md#bauen-schleichen-und-aufbrechen) erklärt die Grenzen.

## 0.5.0-alpha.2 · English

DoorSense Keys now tells Kiln which GitHub ZIP to look for. If you use shortcuts, [update Keys once by hand](README.md#doorsense-keys-on-the-client) and import it into the Library for future notices. The server still uses its own ZIP. Door behaviour and controls are unchanged.

## 0.5.0-alpha.2 · Deutsch

DoorSense Keys gibt jetzt an, nach welchem ZIP Kiln auf GitHub suchen soll. Wenn du Tastenkürzel nutzt, [aktualisiere Keys einmal von Hand](README.de.md#doorsense-keys-auf-dem-client) und importiere es für künftige Hinweise in die Bibliothek. Für den Server gibt es weiterhin ein eigenes ZIP. Türverhalten und Bedienung bleiben gleich.

## 0.5.0-alpha.1 · English

Server owners can [adjust opening distances, the closing radius and the delay](README.md#server-distances-and-closing-delay) in the Kiln launcher or the server config file. Existing distances and timing remain the defaults. No client update is needed. DoorSense Keys is optional and its controls are unchanged.

## 0.5.0-alpha.1 · Deutsch

Als Serverbetreiber kannst du [Öffnungsabstände, Schließradius und Wartezeit einstellen](README.de.md#abstände-und-schließzeit-auf-dem-server). Das geht im Kiln-Launcher oder direkt in der Serverdatei. Ohne Änderungen gelten die bisherigen Werte. Spieler brauchen kein Update. Die Bedienung mit dem optionalen DoorSense Keys bleibt gleich.

## 0.4.0-alpha.3 · English

This maintenance release keeps the same door modes and controls. The server checks that Kiln can store player preferences before reading or writing them. Players still need no download. [DoorSense Keys remains optional](README.md).

Both packages use SDK 33.37 and require mod API 0.2.79 or later. The in-game test targets Kiln 33.37 only. Checks on 33.36 are offline only and cover the server DLL and both manifests. They cannot verify client input or window rendering. Multiplayer remains unverified.

## 0.4.0-alpha.3 · Deutsch

Türmodi und Bedienung bleiben in dieser Wartungsversion gleich. Bevor der Server persönliche Einstellungen liest oder schreibt, prüft er, ob Kiln den Speicherdienst anbietet. Spieler brauchen weiterhin keinen Download. [DoorSense Keys bleibt optional](README.de.md).

Beide Pakete verwenden das SDK 33.37 und setzen mindestens Mod-API 0.2.79 voraus. Die Spielprobe ist nur für Kiln 33.37 vorgesehen. Für 33.36 prüfen wir die Server-DLL und beide Manifeste ausschließlich offline. Damit bleiben Tasteneingaben und die Fensteranzeige auf dem Client ungeprüft. Der Mehrspielertest steht aus.

## 0.4.0-alpha.2 · English

Doors can now open before the **E** prompt appears. Walk straight towards the door and look at it. Swinging doors open away from you. Small doors can open from 2.8 metres and large doors from 3.4 metres. The two huge gates use your speed to extend that range to at most 6 metres. They can still slow you down.

- **Residents** can no longer open doors themselves in **Players only** or **Players + tame animals**. Leave another route to their beds. In modes that allow NPCs, DoorSense closes the door after a confirmed resident interaction once the passage is clear. In Manual mode, DoorSense leaves resident interactions to the game.
- **Irrigation gates** start in Manual and ignore build presets. Enable each gate separately with the hammer and **Ctrl+F7** or **Ctrl+F8** in DoorSense Keys, or use the chat menu.
- Closing a door by hand still takes priority after a mode change. Build presets now expire after two seconds away from the hammer or door, and ambiguous placements preserve existing settings.

On a Windows dedicated server with Kiln, stop the empty server and back up the world, configuration, mods and Kiln data together. Extract `korwerk-doorsense-0.4.0-alpha.2.zip` once and replace the old package in `kiln/mods/` with the unopened `.kiln` file. Players need no download. The optional `korwerk-doorsense-keys-0.4.0-alpha.2.zip` provides the same shortcuts and settings window. See the [installation and rollback guide](README.md).

One player tested 40 door models across development builds. The two irrigation gates stayed manual by default. Automatic opening of irrigation gates and multiplayer remain unverified.

## 0.4.0-alpha.2 · Deutsch

Türen können sich jetzt öffnen, bevor der Hinweis für **E** erscheint. Geh gerade auf die Tür zu und schau sie an. Schwingtüren öffnen sich von dir weg. Kleine Türen reagieren aus bis zu 2,8 Metern, große aus bis zu 3,4 Metern. Bei den beiden Riesentoren steigt der Abstand mit deinem Tempo auf höchstens 6 Meter. Sie können dich weiterhin kurz bremsen.

- **Bewohner** können Türen bei **Nur Spieler** und **Spieler + zahme Tiere** auch selbst nicht mehr öffnen. Lass ihnen einen anderen Weg zu ihren Betten. In den Modi mit NPCs schließt DoorSense nach einer eindeutig erkannten Bedienung durch einen Bewohner, sobald der Durchgang frei ist. Bei „Manuell“ überlässt die Mod die Bedienung durch Bewohner dem Spiel.
- **Bewässerungsschleusen** beginnen im Modus „Manuell“ und ignorieren die Bauvorgabe. Aktiviere jede Schleuse einzeln mit dem Hammer und **Strg+F7** oder **Strg+F8** in DoorSense Keys. Alternativ nutze die Auswahl im Chat.
- Schließt du eine Tür von Hand, bleibt sie auch nach einem Moduswechsel zunächst zu. Die Bauvorgabe endet nach zwei Sekunden ohne Hammer oder Tür. Ist die Zuordnung beim Bauen unklar, bleiben vorhandene Einstellungen erhalten.

Stoppe den leeren Windows-Dedicated-Server mit Kiln und sichere Welt, Konfiguration, Mods und Kiln-Daten gemeinsam. Entpacke `korwerk-doorsense-0.4.0-alpha.2.zip` einmal und ersetze das alte Paket in `kiln/mods/` durch die ungeöffnete `.kiln`-Datei. Spieler brauchen keinen Download. Das optionale Paket `korwerk-doorsense-keys-0.4.0-alpha.2.zip` bietet die gewohnten Tastenkürzel und das Einstellungsfenster. Einzelheiten stehen in der [Anleitung zu Installation und Rückbau](README.de.md).

Ein Spieler hat während der Entwicklung insgesamt 40 Türmodelle getestet. Beide Bewässerungsschleusen blieben wie vorgesehen im Handbetrieb. Die Automatik der Schleusen und der Mehrspielerbetrieb sind noch ungeprüft.

## 0.4.0-alpha.1 · English

Choose who opens each door. At a barn, use **Players + tame animals** to let your animals reach the trough without a passing crafter opening the door. At a workshop, pick **Players + NPCs**. Doors without a saved mode still open for players only.

- **Server** — install `korwerk-doorsense-0.4.0-alpha.1.zip` on a Windows dedicated server with Kiln. Stop the empty server, back up your world, settings and Kiln data, then replace the old DoorSense package with the single `.kiln` file from the ZIP. Keep other door mods disabled.
- **Optional client** — `korwerk-doorsense-keys-0.4.0-alpha.1.zip` adds a hammer prompt, quick switching with **Ctrl+F7** and door settings and build presets with **Ctrl+F8**. Without Keys, use the private chat selection. Put the hammer away before walking through.

One player tested this unofficial alpha with Kiln 33.36. The barn door opened and closed for the player and a goat in separate passes. Automated tests cover the NPC exclusion. A live NPC pass at the barn and multiplayer remain unverified. Read the [setup and rollback guide](https://github.com/Korwerk-Mods/enshrouded-doorsense/blob/v0.4.0-alpha.1/README.md).

## 0.4.0-alpha.1 · Deutsch

Du bestimmst für jede Tür, wer sie automatisch öffnet. Mit **Spieler + zahme Tiere** kommen deine Tiere zum Trog. Läuft ein Handwerker am Stall vorbei, bleibt die Tür zu. Für die Werkstatt kannst du **Spieler + NPCs** wählen. Türen ohne gespeicherten Modus öffnen sich weiterhin nur für Spieler.

- **Server** — Installiere `korwerk-doorsense-0.4.0-alpha.1.zip` auf dem Windows-Dedicated-Server mit Kiln. Stoppe den leeren Server und sichere Welt, Einstellungen und Kiln-Daten. Ersetze das alte DoorSense-Paket durch die einzelne `.kiln`-Datei aus dem ZIP. Lass andere Türmods deaktiviert.
- **Optional für Spieler** — Mit `korwerk-doorsense-keys-0.4.0-alpha.1.zip` siehst du beim Zielen mit dem Bauhammer die Tastenkürzel. **Strg+F7** wechselt den Modus, **Strg+F8** öffnet die Einstellungen für diese Tür und deine Bauvorgabe. Ohne Keys bleibt die private Auswahl im Chat. Leg den Hammer vor dem Durchgehen weg.

Im Einzeltest dieser inoffiziellen Alpha mit Kiln 33.36 öffnete und schloss sich die Stalltür zuerst für den Spieler und dann für eine Ziege. Den Ausschluss von NPCs prüfen automatisierte Tests. Die Gegenprobe mit einem NPC am Stall und der Mehrspielertest stehen aus. Lies vor dem Wechsel die [Anleitung zu Installation und Rückbau](https://github.com/Korwerk-Mods/enshrouded-doorsense/blob/v0.4.0-alpha.1/README.de.md).

## 0.3.0-beta.1 · English

Walk through your crafted base doors without pressing E. DoorSense opens the door you are looking at when the game selects it for interaction. It waits for the area to clear before closing doors it opened. Manual use takes priority. Locked doors are excluded.

This first beta of Korwerk’s unofficial Enshrouded mod runs on the dedicated server alone. Players need no downloads. Install Kiln on the server, extract the ZIP once and put the unopened `.kiln` file in `kiln/mods/`. Remove other door mods first. The update channel includes beta releases.

One player tested the prototype. Multiplayer, including players passing each other in a doorway, remains unverified. Please read the [setup, limitations and removal instructions](https://github.com/Korwerk-Mods/enshrouded-doorsense/blob/v0.3.0-beta.1/README.md) before installing.

## 0.3.0-beta.1 · Deutsch

Geh durch deine selbst gebauten Basistüren, ohne E zu drücken. DoorSense öffnet die Tür, die du ansiehst, sobald das Spiel sie zur Bedienung auswählt. Nach dem Durchgang wartet die Mod, bis der Bereich frei ist. Sie schließt nur Türen, die sie selbst geöffnet hat. Die Handbedienung hat Vorrang. Türen mit Schloss bleiben außen vor.

Die erste Beta dieser inoffiziellen Enshrouded-Mod von Korwerk läuft allein auf dem Dedicated Server. Spieler brauchen keinen Download. Installiere Kiln auf dem Server, entpacke das ZIP einmal und lege die ungeöffnete `.kiln`-Datei in `kiln/mods/`. Entferne vorher andere Türmods. Der Updatekanal berücksichtigt auch Betas.

Ein Spieler hat den Prototyp getestet. Die Prüfung im Mehrspielerbetrieb steht noch aus, insbesondere bei Gegenverkehr in der Tür. Lies vor der Installation die [Anleitung mit Grenzen und Rückbau](https://github.com/Korwerk-Mods/enshrouded-doorsense/blob/v0.3.0-beta.1/README.de.md).
