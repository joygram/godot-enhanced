# Sourced by the project installer after toolchain provisioning.
# 6) 토큰·설정
TOKEN="${BUILD_AGENT_TOKEN:-}"
[ -n "$TOKEN" ] || [ ! -f "$CONF_DIR/agent.env" ] || TOKEN="$(sed -n 's/^BUILD_AGENT_TOKEN=//p' "$CONF_DIR/agent.env" | tr -d "'\"")"
[ -n "$TOKEN" ] || TOKEN="$(openssl rand -hex 24)"
GHTOKEN=""
[ ! -f "$CONF_DIR/agent.env" ] || GHTOKEN="$(sed -n 's/^GH_TOKEN=//p' "$CONF_DIR/agent.env" | tr -d "'\"")"
if [ "${WITH_GH:-0}" = 1 ] && have gh && gh auth token >/dev/null 2>&1; then GHTOKEN="$(gh auth token)"; fi
BIND="${BUILD_AGENT_HOST:-$(tailscale ip -4 2>/dev/null | head -1 || true)}"
BIND="${BIND:-127.0.0.1}"
umask 077
mkdir -p "$CONF_DIR"
DOTNET_PATH=""; [ -d "$HOME/.dotnet" ] && DOTNET_PATH="$HOME/.dotnet:"
{
	printf 'BUILD_AGENT_TOKEN=%q\n' "$TOKEN"
	printf 'BUILD_AGENT_PORT=%q\n' "$PORT"
	printf 'BUILD_AGENT_HOST=%q\n' "$BIND"
	printf 'PATH=%q\n' "$DOTNET_PATH$HOME/.local/bin:/usr/local/bin:/opt/homebrew/bin:/usr/bin:/bin:/usr/sbin:/sbin"
	[ -z "$DOTNET_PATH" ] || printf 'DOTNET_ROOT=%q\n' "$HOME/.dotnet"
	# 서비스는 로그인 키링에 접근 못 함 → gh 토큰 직접 전달 (릴리스 업로드용)
	[ -z "$GHTOKEN" ] || printf 'GH_TOKEN=%q\n' "$GHTOKEN"
} > "$CONF_DIR/agent.env"
chmod 600 "$CONF_DIR/agent.env"
RUNNER="$CONF_DIR/run-agent.sh"
cat > "$RUNNER" <<EOF
#!/usr/bin/env bash
# mise 가 저장소 mise.toml 의 node·python·scons 를 PATH 에 올린 채 에이전트 실행
set -a; source "$CONF_DIR/agent.env"; set +a
cd "$REPO_DIR" && exec $AGENT_COMMAND
EOF
chmod +x "$RUNNER"

# 7) 서비스 (macOS 데몬만 sudo 한 번, 나머지 sudo 없음)
if [ "${SKIP_SERVICE:-0}" = "1" ]; then say "서비스 등록 건너뜀"
elif [ "$OS" = "Darwin" ]; then
	LABEL="${AGENT_LABEL:-com.deuk.build-agent}"
	AGENT_PLIST="$HOME/Library/LaunchAgents/$LABEL.plist"
	DAEMON_PLIST="/Library/LaunchDaemons/$LABEL.plist"
	plist() { # $1 = 추가 키
		cat <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>Label</key><string>$LABEL</string>
<key>ProgramArguments</key><array><string>$RUNNER</string></array>
<key>RunAtLoad</key><true/><key>KeepAlive</key><true/><key>ThrottleInterval</key><integer>10</integer>
<key>StandardOutPath</key><string>$CONF_DIR/agent.log</string>
<key>StandardErrorPath</key><string>$CONF_DIR/agent.log</string>
$1
</dict></plist>
EOF
	}
	# 데몬(시스템 영역) = 부팅 때 시작, 로그인 불필요. sudo 한 번 필요. BUILD_AGENT_LOGIN_ONLY=1 또는 sudo 불가 → 로그인 세션 에이전트
	if [ "${BUILD_AGENT_LOGIN_ONLY:-0}" != "1" ] && sudo -v; then
		say "서비스: launchd 데몬 (부팅 때 시작, 로그인 불필요)"
		launchctl bootout "gui/$(id -u)" "$AGENT_PLIST" 2>/dev/null || true
		rm -f "$AGENT_PLIST"
		plist "<key>UserName</key><string>$(id -un)</string>
<key>EnvironmentVariables</key><dict><key>HOME</key><string>$HOME</string></dict>" > "$CONF_DIR/$LABEL.plist"
		sudo launchctl bootout system "$DAEMON_PLIST" 2>/dev/null || true
		sudo install -m 644 -o root -g wheel "$CONF_DIR/$LABEL.plist" "$DAEMON_PLIST"
		sudo launchctl bootstrap system "$DAEMON_PLIST"
		# 주소가 Tailscale 이면 Tailscale 도 부팅 때 떠야 닿음 (앱판은 로그인 뒤 시작 → 시스템 데몬판 tailscaled 필요)
		[ "$BIND" = "0.0.0.0" ] || echo "⚠ 에이전트 주소 $BIND = Tailscale. 로그인 없이 닿으려면 Tailscale 도 시스템 데몬으로 떠 있어야 함"
	elif [ -f "$DAEMON_PLIST" ]; then
		say "서비스: 기존 launchd 데몬 유지 (실행 파일 $RUNNER 갱신됨)"
		pkill -f "$AGENT_PATTERN" || true   # KeepAlive → 새 설정으로 재시작
	else
		say "서비스: launchd 로그인 세션 (재부팅 뒤 로그인해야 시작)"
		mkdir -p "$(dirname "$AGENT_PLIST")"
		plist "" > "$AGENT_PLIST"
		launchctl bootout "gui/$(id -u)" "$AGENT_PLIST" 2>/dev/null || true
		launchctl bootstrap "gui/$(id -u)" "$AGENT_PLIST"
	fi
elif systemctl cat $AGENT_SERVICE.service >/dev/null 2>&1; then
	say "서비스: 기존 systemd 서비스 유지 (실행 파일 $RUNNER 갱신됨)"
	pkill -f "$AGENT_PATTERN" || true   # Restart=always → 새 설정으로 재시작
else
	say "서비스: 사용자 영역 (crontab @reboot + 감시 루프)"
	LOOP="$CONF_DIR/agent-loop.sh"
	printf '#!/usr/bin/env bash\nwhile true; do "%s" >> "%s/agent.log" 2>&1; sleep 5; done\n' "$RUNNER" "$CONF_DIR" > "$LOOP"
	chmod +x "$LOOP"
	( crontab -l 2>/dev/null | grep -Fv "$LOOP" || true; echo "@reboot $LOOP" ) | crontab -
	pkill -f "$LOOP" || true; pkill -f "$AGENT_PATTERN" || true
	nohup "$LOOP" >/dev/null 2>&1 &
fi

say "완료 — 에이전트 $BIND:$PORT"
echo "토큰 저장 위치: $CONF_DIR/agent.env"
echo "로그: $CONF_DIR/agent.log (systemd 서비스면 journalctl -u $AGENT_SERVICE)"
