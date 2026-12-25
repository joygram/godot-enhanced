#!/usr/bin/env bash
# 진단: 맥 에이전트가 응답을 멈춘 이유 확인 (잠자기, 재부팅, 커널 충돌, 메모리, 디스크). 읽기만 함
section() { printf '\n== %s\n' "$1"; }
section "가동 시간"; uptime; sysctl -n kern.boottime
section "재부팅과 종료 기록"; last reboot | head -8; last shutdown | head -8
section "지난 종료 원인 (음수 = 비정상)"
log show --last 3d --style compact --predicate 'eventMessage CONTAINS "Previous shutdown cause"' 2>/dev/null | tail -8 | cut -c1-200
section "전원 설정"; pmset -g custom; pmset -g ps
section "잠자기를 막는 프로그램"; pmset -g assertions | sed -n 1,25p
section "잠자기와 깨어남 기록"
pmset -g log | grep -E ' (Sleep|Wake|Shutdown|Start|DarkWake) +' | grep -vE 'Maintenance Sleep|Assertions' | tail -40 | cut -c1-190
section "커널 충돌과 강제 종료 보고서"
ls -lt /Library/Logs/DiagnosticReports "$HOME/Library/Logs/DiagnosticReports" 2>/dev/null | grep -iE 'panic|jetsam|shutdownstall|node|clang|tailscale|total' | head -20
section "메모리"; sysctl -n hw.memsize hw.ncpu; vm_stat | head -8; sysctl vm.swapusage; memory_pressure 2>/dev/null | tail -1
section "디스크"; df -h / | tail -1
section "서비스"; ls /Library/LaunchDaemons "$HOME/Library/LaunchAgents" 2>/dev/null | grep -iE 'godot|tailscale'
pgrep -fl 'tailscaled|Tailscale' | cut -c1-120 | head -5
section "에이전트 기록"; tail -25 "$HOME/.config/godot-enhanced/agent.log" 2>/dev/null | cut -c1-200
exit 0
