# Korwerk DoorSense

[English](README.md) · [Versionshinweise](RELEASE.md) · [MIT](LICENSE)

Geh auf deine selbst gebaute Tür zu und schau sie an. Sobald das Spiel dir die Tür als Ziel für **E** anbietet, kann DoorSense sie öffnen. Du kannst direkt durchgehen. Die Tür schließt sich wieder, wenn der Durchgang frei ist.

DoorSense ist eine inoffizielle Community-Mod von Korwerk für Enshrouded. Sie läuft auf dem Windows-Dedicated-Server. Spieler brauchen weder Kiln noch eine Mod. Keen Games ist an diesem Projekt nicht beteiligt.

## Installation

**0.3.0-beta.1 ist eine Vorabversion. Der Mehrspielertest steht aus.** Der Einzeltest des Vorgängers lief mit Serverbuild 27410843, Steam-Client 27410447 und [Kiln 0.2.0-dev.33.34](https://github.com/frostdev-ops/kiln/releases/tag/v0.2.0-dev.33.34). Für die Beta empfehlen wir denselben Stand auf einer getrennten Testkopie.

1. Stoppe den leeren Testserver. Sichere Welt, Konfiguration und Mods. Installiere auf dem Server die passende Laufzeitumgebung nach der [Kiln-Anleitung](https://frostdev.io/kiln/wiki/servers).
2. Vergleiche die SHA-256 des ZIPs mit der veröffentlichten Prüfsumme. Entpacke das ZIP einmal und lege die geschlossene Datei mit der Endung `.kiln` in `kiln/mods/`. Entferne vorher ältere Versionen und andere Türmods.
3. Starte den Server für einen Trockenlauf mit der Umgebungsvariable `DOORSENSE_DRY_RUN=1`. Geh auf eine geschlossene Tür zu und dann einige Meter zurück. Im Serverlog solltest du „würde öffnen“ und „würde schließen“ lesen. Die Tür bleibt zu.
4. Stoppe den leeren Server, entferne die Variable und starte ihn erneut. Suche im Log nach „Automatik aktiv“. Geh durch die Tür und einige Meter weiter. Probiere auch die Handbedienung mit **E** aus.

## Welche Türen reagieren?

Kleine und große herstellbare Türen in einer Bauzone brauchen freie Sicht und müssen dein persönliches Interaktionsziel sein. Hinter dir kann die Tür deshalb geschlossen bleiben. Schlösser, Geheimtüren und erkannte Schaltungen sind ausgenommen.

Im Umkreis von drei Metern können auch andere Figuren und Tiere die Tür offen halten. Sobald der Bereich frei ist, wartet DoorSense etwa eine Sekunde. Die Mod schließt nur selbst geöffnete Türen. Verliert sie die Zuordnung zum Spieler oder ist der Türzustand unklar, kann die Tür offen bleiben.

Die Handbedienung hat Vorrang. Wenn du selbst schließt, verlasse den Bereich, bevor du dich erneut näherst. Registrierte Schutzzonen oder Schutzobjekte können die Automatik in der ganzen Welt ausschalten. Vermeide andere Mods, die Türen steuern oder die Benutzung einschränken.

## Aktualisieren oder entfernen

Unter [GitHub Releases](https://github.com/Korwerk-Mods/enshrouded-doorsense/releases) findest du nach der Veröffentlichung auch Betas. Sichere zuerst den bisherigen Stand. Tausche die Datei bei gestopptem, leerem Server aus und wiederhole nach dem Neustart die Kontrolle. Entferne den Prototyp `indy-door` von Hand, weil er eine andere Mod-ID hat.

Zum Deinstallieren entfernst du DoorSense bei gestopptem Server. Prüfe nach Neustart und Beitritt die Handbedienung. Für einen Rückwechsel installierst du die letzte passende Version und spielst bei Bedarf die zugehörige Sicherung ein.

Gib bei einer [Fehlermeldung](https://github.com/Korwerk-Mods/enshrouded-doorsense/issues) die Versionen von Spiel, Kiln und Mod an. Beschreibe Türtyp, weitere Mods und die Schritte zum Nachstellen. Lass persönliche Daten und Rohlogs weg.

## Selbst bauen

Du brauchst Linux x64 mit .NET SDK 10.0.405, Bash, curl, jq, unzip, diffutils und coreutils. Führe in einem frischen Klon in diesem Ordner `bash build.sh` aus. Das Skript prüft die Prüfsummen von [Kiln SDK, API und TestKit](https://github.com/frostdev-ops/kiln/blob/v0.2.0-dev.33.34/LICENSE), bezieht die Testpakete über NuGet und prüft nach den Tests beide Archive in `.local/dist/`. Die Abhängigkeiten bleiben außerhalb des Pakets. Die Offline-Tests führen das Weltprogramm im Spiel nicht aus.
