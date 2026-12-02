#!/usr/bin/env bash
# Startet für jedes Plugin unter plugins/ eine Claude-Code-Hintergrundsession
# (Name: plugin-<name>), damit die Core-Session sie per SendMessage ansprechen kann.
# Gibt es schon eine frühere Hintergrundsession dieses Namens (z. B. nach Neustart des
# Rechners), wird sie mit ihrem Verlauf fortgesetzt statt neu begonnen.
# Plugins mit laufender Session werden übersprungen.
# Zusätzliche Argumente gehen an `claude` (z. B. --model sonnet).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PERMISSION_MODE="${PERMISSION_MODE:-auto}"
all="$(claude agents --json --all)"

for dir in "$ROOT"/plugins/*/; do
  dir="${dir%/}"
  name="plugin-$(basename "$dir" | tr '[:upper:]' '[:lower:]')"
  # Nur Sessions mit lebendem Prozess melden einen status (busy/idle/waiting/blocked); tote
  # ("blocked", "done", "failed" nur als state) haben status null. Jeder status gilt als laufend.
  # ponytail: verlässt sich auf status == null für tote Sessions; meldet claude das je anders, wird eine tote Session übersprungen statt fortgesetzt.
  if jq -e --arg d "$dir" 'any(.[]; .cwd == $d and .status != null)' <<<"$all" >/dev/null; then
    echo "• $name läuft bereits – übersprungen"
    continue
  fi
  id="$(jq -r --arg n "$name" '[.[] | select(.name == $n and .kind == "background")] | max_by(.startedAt) | .sessionId // empty' <<<"$all")"
  if [[ -n "$id" ]]; then
    echo "→ Setze $name fort ($id)"
    # Ohne weitere Flags: Mit Flags würde claude eine Kopie statt der Session selbst fortsetzen.
    (cd "$dir" && claude --bg --resume "$id" \
      "Deine Session wurde neu gestartet. Mach mit deinem letzten Auftrag weiter und melde deinen Stand kurz an die Orchestrator-Session. Rückfragen und Freigabe-Bitten schickst du per SendMessage an die Orchestrator-Session, nicht an den User in deiner Session.") \
      || echo "✗ $name konnte nicht fortgesetzt werden"
  else
    echo "→ Starte $name"
    (cd "$dir" && claude --bg -n "$name" --permission-mode "$PERMISSION_MODE" "$@" \
      "Du bist der Agent für dieses Plugin-Repository. Lies seine CLAUDE.md und warte auf Anweisungen der ClubGear-Core-Session. Rückfragen und Freigabe-Bitten schickst du per SendMessage an die Orchestrator-Session, nicht an den User in deiner Session.") \
      || echo "✗ $name konnte nicht gestartet werden"
  fi
done

echo "Übersicht: claude agents"
