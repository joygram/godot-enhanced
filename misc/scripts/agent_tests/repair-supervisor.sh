#!/usr/bin/env bash
# One-time repair for Linux installations started manually after an empty crontab.
set -euo pipefail
conf="$HOME/.config/godot-enhanced"
loop="$conf/agent-loop.sh"
test -x "$loop" && test -x "$conf/run-agent.sh" || exit 1
if systemctl is-active --quiet godot-enhanced-build-agent || systemctl --user is-active --quiet godot-enhanced-build-agent; then
	echo "Managed by systemd"
	exit 0
fi
systemctl is-active --quiet cron
existing="$(LC_ALL=C crontab -l 2>&1)" || {
	[[ "$existing" == "no crontab for "* ]] || exit 1
	existing=""
}
if ! grep -Fxq "@reboot $loop" <<<"$existing"; then
	printf '%s\n@reboot %s\n' "$existing" "$loop" | crontab -
fi
crontab -l | grep -Fxq "@reboot $loop"
if ! pgrep -u "$UID" -f "[b]ash $loop" >/dev/null; then
	nohup "$loop" </dev/null >>"$conf/agent.log" 2>&1 &
fi
echo "Worker supervisor configured"
