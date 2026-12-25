#!/usr/bin/env bash
# 빌드 에이전트 설치 (macOS·Linux). sudo 없이 사용자 영역만 사용.
#   도구 = mise (node·python·uv·scons, 저장소 mise.toml), Emscripten = ~/emsdk, .NET = ~/.dotnet
#
#   curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/misc/scripts/setup_build_agent.sh | bash
#
# 선택 환경 변수:
#   BUILD_AGENT_TOKEN  공유 토큰 (없으면 기존 값 → 없으면 생성)
#   REPO_DIR           소스 위치 (기본 ~/workspace/godot-enhanced)
#   (기본으로 전부 설치: Emscripten = misc/scripts/emscripten-version, .NET 11 + wasm-tools, 웹 측정 도구)
#   WITH_EMSDK=0 / WITH_DOTNET=0  해당 도구 빼기
#   BUILD_AGENT_PORT   기본 8790
#   SKIP_SERVICE=1     서비스 등록 건너뜀 (에이전트가 스스로 재설치할 때)
#   BUILD_AGENT_LOGIN_ONLY=1  macOS: 데몬 대신 로그인 세션 에이전트 (sudo 없이)
set -euo pipefail

REPO_URL="https://github.com/joygram/godot-enhanced.git"
REPO_DIR="${REPO_DIR:-$HOME/workspace/godot-enhanced}"
PORT="${BUILD_AGENT_PORT:-8790}"
EMSDK_VERSION="${EMSDK_VERSION:-$(curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/misc/scripts/emscripten-version | tr -d '[:space:]')}"
CONF_DIR="$HOME/.config/godot-enhanced"
OS="$(uname -s)"
MISE="$HOME/.local/bin/mise"
say() { printf '\n[setup] %s\n' "$*"; }
have() { command -v "$1" >/dev/null 2>&1; }

# 1) 시스템 컴파일러 확인 (설치는 안 함)
say "컴파일러 확인 ($OS)"
if [ "$OS" = "Darwin" ]; then
	xcode-select -p >/dev/null 2>&1 || { xcode-select --install || true; echo "Xcode CLT 설치 완료 후 다시 실행"; exit 1; }
else
	missing=""
	for c in git gcc g++ pkg-config; do have "$c" || missing="$missing $c"; done
	[ -z "$missing" ] || echo "⚠ 없음:$missing → 관리자에게 build-essential pkg-config 등 요청 (Godot Linux 빌드 의존성)"
fi

# 2) mise (사용자 영역)
say "mise"
[ -x "$MISE" ] || curl -fsSL https://mise.run | sh
"$MISE" --version

# 3) 소스
say "소스: $REPO_DIR"
if [ -d "$REPO_DIR/.git" ]; then git -C "$REPO_DIR" fetch -q origin && git -C "$REPO_DIR" checkout -q -f -B main origin/main
else mkdir -p "$(dirname "$REPO_DIR")" && git clone -q "$REPO_URL" "$REPO_DIR"; fi

# 4) 도구 (mise.toml: node, python, uv, scons)
say "도구 설치 (mise install)"
cd "$REPO_DIR"
"$MISE" trust -q "$REPO_DIR/mise.toml"
"$MISE" install -q
"$MISE" exec -- node --version
"$MISE" exec -- scons --version | head -2 | tail -1
"$MISE" exec -- bash misc/scripts/agent_tests/scons-deps.sh

# 5) 선택: Emscripten / .NET (사용자 영역)
if [ "${WITH_EMSDK:-1}" = "1" ]; then
	say "Emscripten $EMSDK_VERSION"
	[ -d "$HOME/emsdk" ] || git clone -q https://github.com/emscripten-core/emsdk.git "$HOME/emsdk"
	"$MISE" exec -- "$HOME/emsdk/emsdk" install "$EMSDK_VERSION"
	"$MISE" exec -- "$HOME/emsdk/emsdk" activate "$EMSDK_VERSION"
fi
if [ "${WITH_DOTNET:-1}" = "1" ]; then
	say ".NET 11 SDK + wasm-tools (~/.dotnet)"
	mkdir -p "$CONF_DIR"
	curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$CONF_DIR/dotnet-install.sh"
	bash "$CONF_DIR/dotnet-install.sh" --channel 11.0 --install-dir "$HOME/.dotnet"
	DOTNET_ROOT="$HOME/.dotnet" "$HOME/.dotnet/dotnet" workload install wasm-tools
	"$HOME/.dotnet/dotnet" --version
fi
# 웹 측정 도구 (맥 = 시스템 Safari·Chrome 확인, 리눅스 = Playwright Chromium)
say "웹 측정 도구"
"$MISE" exec -- bash "$REPO_DIR/misc/scripts/agent_tests/provision-web.sh"

WITH_GH=1
AGENT_LABEL=com.godot-enhanced.build-agent
AGENT_SERVICE=godot-enhanced-build-agent
AGENT_PATTERN='misc/scripts/build_agent[.]mjs'
AGENT_COMMAND='"'"$MISE"'" exec -- node misc/scripts/build_agent.mjs'
source "$REPO_DIR/misc/scripts/deuk-build-agent/service.sh"
