#!/usr/bin/env bash
# 이 기기의 GitHub Actions 셀프 러너 켜기 (원격 터미널 없이). 꺼진 러너만 켬
# 러너 폴더 = $HOME 아래 config.sh 와 .runner 가 있는 폴더 (깊이 3 까지)
# 서비스로 설치된 러너 = systemd (sudo 가 암호 없이 될 때), 아니면 run.sh 를 에이전트 작업과 분리해 띄움
set -uo pipefail
found=0
while IFS= read -r config; do
	dir=$(dirname "$config")
	[ -f "$dir/.runner" ] || continue
	found=$((found + 1))
	name=$(sed -n 's/.*"agentName": *"\([^"]*\)".*/\1/p' "$dir/.runner" | head -1)
	if pgrep -f "$dir/bin/Runner.Listener" >/dev/null; then
		echo "✔ 이미 실행 중: ${name:-?} ($dir)"
		continue
	fi
	echo "꺼짐: ${name:-?} ($dir)"
	cd "$dir" || continue
	if [ -f .service ] && sudo -n true 2>/dev/null; then
		sudo -n ./svc.sh start && echo "  → 서비스 시작 ($(cat .service))"
	else
		[ -f .service ] && echo "  서비스 설치돼 있으나 sudo 는 암호 필요 → run.sh 로 띄움 (재부팅 뒤에는 서비스가 맡음)"
		setsid nohup ./run.sh >"$dir/_diag/agent-start.log" 2>&1 </dev/null &
		echo "  → run.sh 시작"
	fi
	for _ in $(seq 1 20); do pgrep -f "$dir/bin/Runner.Listener" >/dev/null && break; sleep 1; done
	if pgrep -f "$dir/bin/Runner.Listener" >/dev/null; then echo "  ✔ 실행 확인"; else echo "  ✘ 안 뜸"; tail -5 "$dir/_diag/agent-start.log" 2>/dev/null; fi
	[ -f .service ] && systemctl is-enabled "$(cat .service)" 2>/dev/null | sed 's/^/  부팅 시 자동 시작: /'
	[ -f .service ] && systemctl status "$(cat .service)" --no-pager 2>/dev/null | sed -n '1,6p' | sed 's/^/  /'
done < <(find "$HOME" -maxdepth 3 -name config.sh -not -path '*/node_modules/*' 2>/dev/null)
[ "$found" -gt 0 ] || { echo "✘ 러너 폴더 없음 ($HOME 아래 깊이 3)"; exit 1; }
echo "✔ runner-start 끝 (러너 $found 개)"
