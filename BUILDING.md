# godot-enhanced 소스 빌드

- 바로 설치(빌드 없이) = [설치 안내](README.md#install)
- 이 문서 = 소스에서 엔진 빌드: 원클릭 명령, 수동 단계, 원리

## Enhanced 이력과 참조 엔진

- 기본 브랜치 `main`에서 Enhanced와 GDX의 변경을 관리한다. 분리 이전 이력은 `archive/godot-history`에 보존한다.
- Godot은 참조 엔진으로 사용한다. 현재 기준은 `4.8-stable`의 `6b1d9928daae3867beddb1110a99468b4b09cf34`다.
- 다음 이식에서는 기존 기준과 새 업스트림 사이의 차이를 검토하고 필요한 변경을 적용한다. 업스트림을 `main`의 부모로 병합하지 않는다.
- 원본 저작권, 라이선스, 기여자 표시를 유지한다. 이식 커밋에 출처와 적용 범위를 남긴다.
- 분리 전 체크아웃에서는 로컬 변경을 먼저 보존하고 `git fetch origin` 후 `git diff origin/main`으로 비교한다. 이전 계보를 다시 병합하지 않는다.

## 1. 원클릭

```bash
git clone https://github.com/joygram/godot-enhanced.git
cd godot-enhanced
npm run build          # 이 PC 용 편집기 (환경 확인 → 빠진 도구 설치 → 빌드)
```

| 명령 | 결과 |
|---|---|
| `npm run build` | 편집기 `bin/godot.<platform>.editor.<arch>` |
| `npm run build:web` | 웹 템플릿 4종 `bin/godot.web.template_release.wasm32*.zip` |
| `npm run build:csharp` | C# 편집기 `….mono` + `bin/GodotSharp` + `bin/nuget` |
| `npm run doctor[:web\|:csharp]` | 환경 확인만 |
| `npm run setup[:web\|:csharp]` | 빠진 도구 설치만 |

- 필요: Node.js 18+ (npm 실행용)
- SCons 인자 추가: `npm run build -- target=template_release`
- 결과 확인: 빌드 끝에 `--version` 출력, `enhanced-<ENHANCED_VERSION>` 아니면 경고

## 2. 자동 설치 / 수동 단계

| 도구 | 처리 |
|---|---|
| SCons | 자동 (`pip install --user scons`) |
| Emscripten (web) | 자동 (`~/emsdk`, 버전 = `misc/scripts/emscripten-version`) |
| .NET 11 SDK + wasm-tools (csharp) | 자동 (`~/.dotnet`) |
| Linux 빌드 패키지 | 자동 (`sudo apt-get`, 암호 입력) |
| macOS Xcode CLT | 설치 창 띄움 → 끝나면 다시 실행 |
| Windows MSVC | 수동 (아래) |
| git, Python 3.8+ | 수동 (아래) |

수동 명령:

- Windows MSVC:
  `winget install Microsoft.VisualStudio.2022.BuildTools --override "--add Microsoft.VisualStudio.Workload.VCTools --includeRecommended --passive"`
- Windows arm64 편집기: VS Installer → 개별 구성 요소 → "MSVC ARM64 빌드 도구"
- Python: Windows `winget install Python.Python.3.12`, macOS `brew install python`, Linux `sudo apt install python3 python3-pip`
- Linux arm64 크로스 빌드(x86_64 PC): `sudo apt-get install -y g++-aarch64-linux-gnu`

## 3. 원리

- 빌드 도구 = SCons. `scons platform=<windows|linuxbsd|macos|web> target=<editor|template_release|template_debug>`
- 편집기 플래그: `accesskit=no debug_symbols=no` + macOS `vulkan=no angle=no`, Windows `d3d12=no`
- 버전 = `version.py`(Godot 4.8) + `ENHANCED_VERSION` → `4.8.stable.enhanced-1.0.1`
- 편집기는 자기 버전 폴더에서만 템플릿 찾음 → `export_templates/4.8.stable.enhanced-1.0.1/`
- 버전 올린 뒤 이전 버전이 박히면 → `bin/obj` 지우고 다시 빌드

웹 템플릿 4종:

| 파일 | SCons 인자 |
|---|---|
| `web_release.zip` | `module_sqlite_enabled=yes` |
| `web_nothreads_release.zip` | `module_sqlite_enabled=yes threads=no` |
| `web_dlink_release.zip` | `dlink_enabled=yes` |
| `web_dlink_nothreads_release.zip` | `dlink_enabled=yes threads=no` |

- 정적 = SQLite 내장, dlink = GDExtension 용
- 산출 이름 `godot.web.template_release.wasm32[.nothreads][.dlink].zip` → 위 이름으로 템플릿 폴더에

C# 순서:

- C# 편집기(`module_mono_enabled=yes`) → glue(`--generate-mono-glue modules/mono/glue`) → `build_assemblies.py`
- C# 웹 템플릿 = glue 필요 → 편집기 다음 (`module_mono_enabled=yes`, emsdk + wasm-tools)
- 설계: [patches/dotnet-web-export.md](patches/dotnet-web-export.md)

Linux arm64:

- `platform/linuxbsd/detect.py`: x86_64 에서 `arch=arm64` → `aarch64-linux-gnu-*` 자동 사용
- `CC=… CXX=…` 직접 주면 그대로 씀

### 우리 코드 자리

- 새 기능 = `enhanced/modules/<이름>`. 원본 `modules/` 에는 추가 금지 → 고도 업데이트 때 충돌 없음
- 붙는 방법 = `SConstruct` 의 모듈 찾는 폴더 목록 한 줄. `custom_modules` 옵션은 쓰는 사람 몫으로 비워 둠
- 모듈의 include = `Dir("...")` 로 자기 폴더 기준
- 원본 파일 수정 = 모듈로 할 수 없을 때만, 부르는 줄만 남기고 내용은 모듈에

## 버전 기준

**제품 버전은 저장소 루트의 [ENHANCED_VERSION](ENHANCED_VERSION) 하나만 사용해요.** 현재 표기는 Godot Enhanced 1.0.1 (Godot 4.8)이에요. `version.py`는 기반 Godot 식별에 사용해요. 에디터, 내보내기 템플릿, C# 키트, 번들 GDX에 독립적인 제품 버전을 부여하지 않아요. 설치 파일의 `4.8.0-1.0.1`에서 앞부분은 기반 Godot, 뒷부분은 Enhanced 버전이에요.

### 버전을 올리는 기준

| 변경 | 예시 | 배포 범위 |
|---|---|---|
| MAJOR | 기존 프로젝트나 공개 API를 그대로 사용할 수 없어 이행 작업이 필요한 변경 | 새 버전 전체 |
| MINOR | 기존 프로젝트와 호환되는 새 엔진 기능이나 공개 API 추가 | 새 버전 전체 |
| PATCH | 런타임 오류 수정, 내보내기 결과를 바꾸는 수정, 호환성을 유지하는 보안 패치 | 새 버전 전체 |
| 같은 버전의 패키지 갱신 | 에디터 전용 수정, GDX CLI·스킬·검사 도구, 패키징 수정 | 바뀐 파일만 |
| 문서만 변경 | 저장소 안내나 예시 수정 | 저장소만 갱신 |

- 변경이 겹치면 가장 높은 단계로 결정해요. 기반 Godot을 바꿀 때도 호환성과 기능 변화를 판단해 Enhanced 버전을 올려요.
- 에디터만 갱신하려면 기존 템플릿으로 내보낸 게임에서 로딩, 저장, 씬·리소스 해석과 실행 결과가 유지되는지 확인해요. 직렬화, PCK, 런타임 모듈, 내보내기 규약에 영향이 있거나 호환성을 입증하지 못하면 같은 버전 갱신을 중단하고 새 버전 전체를 검증해요.
- 예를 들어 기존 SurfaceFrame을 사용하는 GDX 변환기와 스킬은 1.0.1 도구 갱신으로 배포해요. SurfaceFrame의 엔진 그리기 동작을 고치면 1.0.2, 호환되는 새 런타임 기능을 추가하면 1.1.0으로 배포해요. 숫자는 예시예요.

### 같은 버전에서 배포 파일을 구분하는 법

- 릴리스 태그와 템플릿 폴더를 유지해요. 릴리스 노트에 변경 범위, 빌드 커밋, 파일명, SHA-256과 설치 방법을 기록해요. 커밋과 해시는 빌드 추적용이에요. 설치자가 별도 호환 버전을 선택할 필요가 없어요.
- GDX만 변경하면 해당 에디터 릴리스에 커밋이 포함된 도구 ZIP을 추가해요. 기존 에디터 ZIP에 이미 들어 있는 GDX는 그대로이므로 별도 도구 설치가 필요한지 안내해요.
- 에디터 실행 파일만 변경하면 해당 플랫폼의 에디터 패키지만 검증해요. 현재 설치기는 같은 태그의 `.installed`가 있으면 건너뛰므로 기존 ZIP을 덮어쓰는 것만으로 자동 갱신되지 않아요. 교체 배포 전 기존 설치자의 갱신 경로를 확인하고 수동 설치가 필요하면 별도 빈 폴더에 압축을 푸는 방법을 안내해요.
- 공개한 태그를 다른 커밋으로 옮기지 않아요. 이전 릴리스 정리는 설치기, 고정 링크, 지원 중인 Godot 계열과 대체 파일을 확인한 뒤 별도로 결정해요.

## 4. 엔진 패치 흐름

1. 소스 수정
2. `npm run local` = 편집기 빌드 → 웹 템플릿 빌드 → 로컬 설치
3. `godot-enhanced` 로 실제 프로젝트 확인 (로컬 설치 = `~/.godot-enhanced/local`)
4. [버전 기준](#버전-기준)에 따라 새 제품 버전이 필요할 때만 `ENHANCED_VERSION` 올림 → 커밋·푸시
5. 새 제품 버전은 `npm run release`로 빠진 자산을 빌드·업로드해요. 같은 버전의 패키지 갱신은 위 절차를 따라요.
6. 사용자 쪽 = install 명령 재실행 → 최신 릴리스

- 편집기만: `npm run build && npm run install:local`
- C#: `npm run build:csharp && npm run install:local:csharp`
- 로컬 설치 ↔ 릴리스 설치 = 같은 명령 `godot-enhanced`, 마지막 실행한 쪽이 연결됨

### Godot 4.8 로컬 검증 및 원격 빌드 준비

1. `npm run local`로 편집기와 웹 템플릿 4종을 빌드합니다. `godot-enhanced --version`과 템플릿 폴더의 Enhanced 버전이 같아야 합니다. Git 해시가 없는 소스 빌드도 마지막 버전 숫자를 유지합니다.
2. 로컬 편집기 경로를 `GDX_ENGINE`으로 지정하고 `node misc/gdx/test/run.mjs`로 데스크톱 명령을 검사합니다.
3. 정적·dlink 각각 스레드 사용과 미사용으로 Web 내보내기를 실행합니다. 정적 빌드에서는 내장 SQLite로 DB를 열고 조회합니다. dlink에서는 브라우저가 `.side.wasm`을 정상적으로 불러오는지 확인합니다.
4. 실제 게임의 진입과 저장 복원, 브라우저 부팅을 확인합니다. C# 편집기와 웹 키트는 별도 빌드입니다.
5. 아래 명령으로 각 에이전트의 대기 상태를 확인합니다. 원격 작업에는 같은 검증 커밋을 지정하고, Linux x86_64·arm64와 macOS arm64·x86_64를 각각 빌드합니다. macOS는 두 결과를 합쳐 universal 앱을 만듭니다.

```sh
node misc/scripts/remote_build.mjs linux --status
node misc/scripts/remote_build.mjs mac --status
```

## 5. 릴리스 (관리자)

- `npm run release` = 3종 릴리스에서 빠진 자산만 빌드 → 초안에 업로드 → 전체 확인 → 셋을 함께 공개
- 공개 조건 = 편집기, 웹, C# 자산 전부. 하나라도 빠지면 초안 유지, 설치기와 게임은 이전 릴리스 사용
- `npm run release -- editor` (또는 `web`, `csharp`) = 선택한 종류의 누락 파일만 빌드해요. 이미 있는 파일을 다시 빌드하지 않으며 최종 검사는 세 종류 모두에 적용해요.
- `npm run release:check` = 빌드 없이 빠진 자산 확인
- 세 릴리스 = 같은 `ENHANCED_VERSION` (편집기 ↔ 템플릿 폴더 일치)

| 릴리스 | 자산 | 빌드 위치 |
|---|---|---|
| `editor-<버전>` | Windows·Linux x86_64·arm64, macOS universal | 이 PC, linux, mac |
| `web-template-<버전>` | 웹 템플릿 4종 | linux |
| `dotnet-web-<버전>` | C# 웹 템플릿 4종 + 키트 3종 | linux, mac, 이 PC |

### 원격 빌드 설정 (.env)

- 원격 빌드 = 빌드 에이전트(`misc/scripts/build_agent.mjs`)에 HTTP 로 요청, SSH 없음
- 내부망 주소·토큰 = 저장소 `.env` 에만. 커밋 금지 (`.gitignore`)
- 시작: `cp .env.example .env` → 값 채움

```ini
BUILD_AGENT_LINUX_HOST=<linux 에이전트 주소>
BUILD_AGENT_LINUX_TOKEN=<토큰>
BUILD_AGENT_MAC_HOST=<mac 에이전트 주소>
BUILD_AGENT_MAC_TOKEN=<토큰>
# BUILD_AGENT_PORT=8790
```

- 키 = `BUILD_AGENT_<별칭>_HOST`·`_TOKEN`. 별칭 `linux`·`mac` = 릴리스 스크립트가 씀
- 예비 머신: `BUILD_AGENT_<별칭>_<이름>_HOST`, `_TOKEN` (예: `BUILD_AGENT_LINUX_W01_HOST`). 본체가 바쁘거나 꺼져 있으면 예비를 이름순으로 씀. 직접 지정 = `remote_build.mjs linux_w01 …`
- C# 릴리스 = 시작할 때 고른 한 대로 끝까지 (편집기, 템플릿, 키트가 같은 머신에 있어야 함)
- 우선순위: 환경 변수 → `.env` → `~/.config/godot-enhanced/agents.json`
- 토큰 = 에이전트 쪽 `~/.config/godot-enhanced/agent.env` 의 `BUILD_AGENT_TOKEN`
- 에이전트 설치: `curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/misc/scripts/setup_build_agent.sh | bash`
- macOS 에이전트 = launchd 데몬 (`/Library/LaunchDaemons`) → 부팅 때 시작, 로그인 불필요. 설치 때 sudo 한 번
- 기존 로그인 세션 에이전트 → 설치 명령 재실행으로 데몬 전환. sudo 없이 두려면 `BUILD_AGENT_LOGIN_ONLY=1`
- 에이전트 주소가 Tailscale 이면 Tailscale 도 시스템 데몬으로 떠야 로그인 없이 닿음
- 맥 에이전트 불통 시 = CI 로 맥만: `gh workflow run enhanced_editor_release.yml -f platforms=macos` (C# = `enhanced_dotnet_release.yml`)
- 릴리스 노트·로그에 주소 안 남김 (노트 = "Built on a build agent")
