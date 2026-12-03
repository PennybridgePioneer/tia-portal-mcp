# Konzept: Remote-Worker über TCP/IP

Status: Konzept (nicht umgesetzt)

## Ziel

Der Worker (`TiaMcpServer.OpennessWorker`, net48) soll auf einem anderen PC laufen als der Server
(`TiaMcpServer`, net10.0). Heute spricht der Host mit dem Worker über stdin/stdout eines selbst
gestarteten Prozesses. Künftig soll alternativ eine TCP-Verbindung genutzt werden.

## Entscheidung: kein kompletter Umbau

Die Zwei-Prozess-Architektur ist dafür bereits richtig geschnitten. Der Transport ist an zwei
Stellen gekapselt:

- Host: `PersistentWorkerTransport` (Prozessstart, `StandardInput`/`StandardOutput`, Stderr-Pump).
- Worker: Request-Schleife in `Main` (`Console.In.ReadLine` / `Console.Out.WriteLine`).

Der Worker muss net48 bleiben (Openness nutzt .NET-Framework-Remoting), der Host net10.0
(MCP-stdio zum Client). Contracts, JSON-Protokoll (NDJSON, UTF-8), Zugriffsmodi, Pipeline und
Tests bleiben unverändert. Der stdio-Modus bleibt Default (Abwärtskompatibilität).

## Zielbild

- Worker läuft als TCP-Listener auf dem TIA-PC: `--listen <ip:port>` (Env `TIA_MCP_WORKER_LISTEN`).
- Host verbindet sich mit `--worker-endpoint host:port` (Env `TIA_MCP_WORKER_ENDPOINT`);
  Priorität CLI > Env > Default, analog `WorkerTimeoutParser`.
- Genau eine Verbindung gleichzeitig (Openness serialisiert Portal-Zugriff); weitere werden abgelehnt.

## Schritte

1. **Transport abstrahieren (Host, ohne Verhaltensänderung)**
   `IWorkerChannel` (`WriteLineAsync`, `ReadLineAsync`, `Close`, `Description`);
   `StdioWorkerChannel` kapselt den bisherigen Prozesscode. `PersistentWorkerTransport` nutzt nur
   den Channel; Gate, Timeout, Hello, Kill-Semantik bleiben. Bestehende Tests
   (`PersistentWorkerTransportLifetimeTests` u. a.) bleiben unverändert grün.
2. **Worker: Listener-Modus**
   Schleife aus `Main` in `RunLoop(TextReader, TextWriter)` extrahieren (stdio und TCP teilen sie).
   Verbindungsabbruch beendet nur die Sitzung, der Worker wartet auf die nächste Verbindung.
   Stderr-Diagnosen gehen im TCP-Modus in eine lokale Logdatei.
3. **Host: `TcpWorkerChannel`**
   Connect mit Timeout, TCP-Keepalive, Request-Timeout gilt weiter (inkl. `hello`). Timeout oder
   Protokollfehler schließen die Verbindung; der nächste Request verbindet neu (ersetzt
   „Kill & Restart"). Neuer Fehlercode `worker_unreachable`; Fehlertexte anpassen, da der Host
   den Remote-Worker nicht neu starten kann.
4. **Sicherheit (Pflicht)**
   - Standard-Bind nur Loopback; Remote-Bind nur explizit.
   - Authentifizierung per Shared Secret im `hello` plus TLS (`SslStream`), alternativ Betrieb nur
     über SSH-Tunnel/VPN (dann als Mindestanforderung dokumentieren).
   - Access-Mode wird im Worker erzwungen; keine höhere Berechtigung als beim Start.
   - Zeilen-/Frame-Größenlimit gegen DoS.
5. **Protokoll und Identität**
   - `hello` erweitern: Protokollversion, Worker-Hostname, PID, Siemens-Version.
     `HostWorkerVersionCheck` (Dateisystem) entfällt remote.
   - **Pfade:** Engineering-Pfade gelten auf dem Worker-PC; lokale Host-Pfade (Temp/Staging, Audit)
     dürfen nicht an den Worker gehen. Zu prüfen: VCI-Export, Archive, XML-Bundle, Staging
     (remote ggf. „nicht unterstützt" oder per Freigabe/UNC).
   - **PIDs:** „Verified foreign PID", Portal-PID und `LocalSession` vergleichen lokale PIDs und
     müssen auf Worker-Identität (Hostname + PID) umgestellt werden.
   - V20/V21: Der Worker auf dem Zielrechner startet selbst die passende Version
     (`openness-worker\V20\net48`).
6. **Doctor, Installer, Doku**
   Doctor-Check „Worker-Endpoint erreichbar" (Handshake, Version, TLS, Token);
   `OpennessWorkerCheck` entfällt remote. README/Installer: Zwei-PC-Beispiel, Firewall-Regel,
   Autostart des Workers in der Benutzersitzung mit TIA-Zugriff. ADR in `docs/adr/`,
   `docs/ARCHITECTURE.md` und Operations-Doku aktualisieren;
   `python -I scripts/verify-docs.py --archive-tag docs-archive-2026-10-30`.
7. **Tests**
   Unit: Endpoint-Parser, `TcpWorkerChannel` gegen lokalen `TcpListener` (Timeout, Abbruch
   mitten im Request, Reconnect, Desync). `FakeWorker` um `--listen` erweitern und die
   IPC-Integrationstests über beide Transporte parametrisieren. Auth-/TLS-Negativtests.
   Linux-Build/-Tests müssen grün bleiben. Live-Abnahme nur auf dem Ziel-PC mit TIA.

## Meilensteine

1. Channel-Abstraktion (Refactor, grün)
2. Worker-Schleife extrahieren, TCP-Listener
3. `TcpWorkerChannel`, Optionen, Fehlerkategorie
4. Auth/TLS
5. Pfad- und Identitätsanalyse mit Anpassungen
6. Doctor, Doku, ADR
7. Live-Abnahme auf dem Zielrechner

## Offene Entscheidungen

- TLS + Token oder nur Tunnel/VPN?
- Soll der Worker nach Verbindungsabbruch Portal und Projekt offen halten (dann Reconnect mit
  Re-Bind; Host-Binding wird heute bei Transportverlust invalidiert)?
- Remote-Features mit Dateiaustausch (VCI, Archive, Bundle): unterstützen oder ausschließen?
- Ein Client pro Worker (Empfehlung) oder mehrere Hosts?

## Alternative mit minimalem Codeaufwand

Worker per SSH-Tunnel, VPN oder `ssh`-Stdio-Wrapper starten. Kaum Codeänderung, löst aber weder
Dauerbetrieb noch sauberen Reconnect.
