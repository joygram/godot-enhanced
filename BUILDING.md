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
- C# 웹 템플릿 = glue 필요 → 편집기 다음 (`module_mono_enabled=yes module_sqlite_enabled=yes`, emsdk + wasm-tools)
- 설계: [patches/dotnet-web-export.md](patches/dotnet-web-export.md)

#### C# 웹 릴리스 보호

- Web 프리셋 → .NET → Web Release Protection 켜기 (`dotnet/web_release_protection=true`, 기본 꺼짐)
- 적용 범위 = Release + 일반 Mono 인터프리터 템플릿 + 서명 없는 게임 DLL. 디버그·다른 플랫폼은 기존 설정 유지
- 보호 시 `RunAOTCompilation=false` 강제. 게임 전용 AOT 템플릿과 함께 사용 금지
- 기본 보호 = 일반 Object 직계 클래스의 비공개 메서드. Web Protect Game Logic 추가 시 확장 보호 (`dotnet/web_protect_game_logic=true`, 기본 꺼짐, 단독 사용 시 효과 없음)
- 확장 보호 = 일반 클래스의 private·internal·public 비가상 메서드, 게임 내 상속·중첩 클래스의 적격 메서드, 비공개 최상위 정적 도우미 클래스 이름
- 자동 보존 = Godot·GodotPlugins 네임스페이스, 외부 기반 클래스 및 해당 파생 스크립트, 속성 접근자·필드·이벤트·가상 메서드·제네릭·인터페이스 구현 클래스·직렬화 특성·문자열과 일치하는 메서드명
- 게임 DLL만 변경. 공개 메서드를 별도 DLL이나 외부 플러그인에서 호출하면 해당 API를 제외하거나 확장 보호 끄기
- publish → 이름 변경 → 재로딩·이름·심볼 검사 → 변경된 바이트로 manifest 해시 계산 → PCK 저장
- 동적 조합·외부 설정으로 찾는 메서드는 `[System.Reflection.Obfuscation(Exclude = true)]` 부여 후 호출 검증
- 원본 C# 스크립트와 게시 폴더의 디버그 심볼 제외. IL 본문·문자열은 여전히 분석 가능. 비밀값 저장 금지
- 로컬 매핑 = `.godot/mono/release-maps/<게임 DLL SHA256>.json`. 오류 분석용으로 빌드별 보관, 배포 제외
- 검증 = Python Playwright와 Chromium 설치 후 저장소 루트에서 `python misc/scripts/agent_tests/web_release_protection.py <.NET 편집기> <web_release.zip>` 실행
- 통과 기준 = 보호 켬·끔 PCK 비교, Chromium의 시그널·리플렉션 계산 결과 43, 일반판 → 확장판 → 일반판 저장값 41 → 42 → 43, `WEB_RELEASE_PROTECTION_OK`

Linux arm64:

- `platform/linuxbsd/detect.py`: x86_64 에서 `arch=arm64` → `aarch64-linux-gnu-*` 자동 사용
- `CC=… CXX=…` 직접 주면 그대로 씀

### 우리 코드 자리

- 새 기능 = `enhanced/modules/<이름>`. 원본 `modules/` 에는 추가 금지 → 고도 업데이트 때 충돌 없음
- 붙는 방법 = `SConstruct` 의 모듈 찾는 폴더 목록 한 줄. `custom_modules` 옵션은 쓰는 사람 몫으로 비워 둠
- 모듈의 include = `Dir("...")` 로 자기 폴더 기준
- 원본 파일 수정 = 모듈로 할 수 없을 때만, 부르는 줄만 남기고 내용은 모듈에

## 버전 기준

**제품 버전은 저장소 루트의 [ENHANCED_VERSION](ENHANCED_VERSION) 하나만 사용해요.** 표기 예시는 Godot Enhanced 1.0.1 (Godot 4.8)이에요. `version.py`는 기반 Godot 식별에 사용해요. 에디터, 내보내기 템플릿, C# 키트, 번들 GDX에 독립적인 제품 버전을 부여하지 않아요. 설치 파일의 `4.8.0-1.0.1`에서 앞부분은 기반 Godot, 뒷부분은 Enhanced 버전이에요.

### 버전을 올리는 기준

**작은 변경도 사용자에게 배포하면 PATCH를 올려요.** 에디터, GDX CLI, 기본 스킬 중 하나만 바뀌어도 적용해요. 여러 수정을 한 번에 배포할 때는 가장 높은 변경 단계로 한 번만 올려요.

| 단계 | 기준 | 1.0.1에서 다음 배포 예시 |
|---|---|---|
| MAJOR | 기존 프로젝트나 공개 API를 계속 사용하려면 이행 작업이 필요한 변경 | 2.0.0 |
| MINOR | 기존 프로젝트와 호환되는 주요 기능이나 공개 API 추가 | 1.1.0 |
| PATCH | 세부 기능 개선, 오류 수정, 기본 스킬 지침 수정, 호환되는 보안·패키징 수정 | 1.0.2 |

저장소 설명만 고치고 제품을 배포하지 않으면 버전을 유지해요. 설치되는 스킬 본문은 제품에 포함돼요.

### 버전과 빌드 범위

- 버전은 사용자에게 배포하는 변경을 기준으로 정해요. 재빌드 범위는 코드와 산출물의 의존성을 기준으로 정해요. 예를 들어 기본 스킬 수정과 런타임 그리기 오류 수정은 각각 PATCH에 해당하고, 후자는 템플릿에도 영향을 줘요.
- 변경된 파일을 기존 공개 버전에 덮어쓰거나 같은 버전의 핫픽스 ZIP으로 추가하지 않아요. 릴리스 노트에는 변경 범위, 빌드 커밋, 파일명과 SHA-256을 기록해요. 커밋과 해시는 빌드 추적에 사용해요.
- 템플릿 재사용은 기존 템플릿으로 내보낸 게임의 로딩, 저장, 씬·리소스 해석과 실행 결과가 유지되고 새 버전의 설치 경로도 검증된 경우에만 가능해요. 기본적으로 설치기와 공개 검사는 같은 버전의 세 릴리스를 요구해요. 1.3.0의 검증된 조합은 아래 예외를 참조해요. 5절의 공개 조건을 지켜요.
- 공개한 태그를 다른 커밋으로 옮기지 않아요. 이전 릴리스 정리는 설치기, 고정 링크, 지원 중인 Godot 계열과 대체 파일을 확인한 뒤 별도로 결정해요.

## 4. 엔진 패치 흐름

1. 소스 수정
2. `npm run local` = 편집기 빌드 → 웹 템플릿 빌드 → 로컬 설치
3. `godot-enhanced` 로 실제 프로젝트 확인 (로컬 설치 = `~/.godot-enhanced/local`)
4. [버전 기준](#버전-기준)에 따라 제품 배포 전에 `ENHANCED_VERSION` 올림 → 커밋·푸시
5. `npm run release -- <editor|web|csharp>`로 바뀐 종류만 빌드해서 공개해요.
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

### Current versions (Godot 4.8.0)

- Editor = 1.3.0, C# web templates and kit = 1.4.0, GDScript web templates = 1.2.0
- Fixes only = patch. New feature, option or public API = minor. Breaking change = major
- What changed since a release: `npm run release -- --plan 4.8.0-1.2.0`
- Release one kind: `npm run release -- csharp`

## 5. 릴리스 (관리자)

- `npm run release -- --plan 4.8.0-1.0.1`로 이전 배포의 에디터·웹·C# 태그 각각과 현재 커밋을 비교해요. 기준 태그 세 개가 로컬에 있어야 해요. 알려지지 않은 경로는 전체 빌드로 분류해요.
- `npm run release -- --build-changed 4.8.0-1.0.1 editor`로 변경 대상으로 판정된 에디터의 누락 파일만 빌드하고 초안에 올려요. 마지막 제품명을 생략하면 변경 대상 전부를 처리해요. 이 명령은 공개하지 않아요.
- 템플릿 소스에 변경이 없다는 판정만으로 새 버전에서의 호환성이 보장되지는 않아요. 공개 전에 설치와 내보내기를 검증하고 아래 검사를 통과해야 해요.

- 편집기, 웹 템플릿, C# 템플릿 = 버전 따로 관리. 메이저와 마이너가 그대로면 `ENHANCED_VERSION` 패치만 올리고 바뀐 종류만 배포
- `npm run release -- csharp` (또는 `editor`, `web`) = 그 종류의 빠진 자산만 빌드 → 초안에 업로드 → 확인 → 공개
- 공개 조건 = 지정한 종류의 자산 전부. 하나라도 빠지면 초안 유지, 설치기와 게임은 이전 릴리스 사용
- `npm run release:check -- csharp` = 빌드 없이 빠진 자산 확인
- 편집기만 올릴 때 = 설치기(`install.sh`, `install.ps1`)에 새 편집기가 쓸 웹 템플릿 버전 기록

| 릴리스 | 자산 | 빌드 위치 |
|---|---|---|
| `editor-<버전>` | Windows·Linux x86_64·arm64, macOS universal | 이 PC, linux, mac |
| `web-template-<버전>` | 웹 템플릿 4종 | linux |
| `dotnet-web-<버전>` | C# 웹 템플릿 4종 + 키트 3종 | linux, mac, 이 PC |

### 원격 빌드 설정 (.env)

- 원격 빌드 = 빌드 에이전트(`misc/scripts/build_agent.mjs`)에 HTTP 로 요청, SSH 없음
- [DeukBuilder 설치와 사용](https://github.com/joygram/deuk-builder/blob/main/README.ko.md) · 기존 원격 명령도 그대로 지원합니다.
- `dbuilder run editors linux_a`로 각 Linux x64 워커에 같은 커밋의 편집기와 C# 바인딩을 준비하세요. 실제 별칭은 `dbuilder list`에서 확인하세요.
- `dbuilder run web linux_a linux_b --dry-run`으로 배정을 확인한 뒤 `--dry-run`을 빼면 두 웹 템플릿을 분산 빌드합니다. 결과는 `bin/remote/<별칭>/`에서 확인하세요. 이 명령은 릴리스를 게시하지 않습니다.
- 공용 머신 목록은 `~/.config/deuk-build-agent/agents.json`에 보관합니다. 주소와 토큰은 커밋하지 마세요.
- 기존 .env는 `dbuilder import-env .env`로 처음 한 번 가져옵니다. 새 머신은 `dbuilder pair linux_NAME HOSTNAME`으로 등록합니다. 아래는 이전 설정 형식입니다.

```ini
BUILD_AGENT_LINUX_HOST=<linux 에이전트 주소>
BUILD_AGENT_LINUX_TOKEN=<토큰>
BUILD_AGENT_MAC_HOST=<mac 에이전트 주소>
BUILD_AGENT_MAC_TOKEN=<토큰>
# BUILD_AGENT_PORT=8790
```

- 키 = `BUILD_AGENT_<별칭>_HOST`·`_TOKEN`. 별칭 `linux`·`mac` = 릴리스 스크립트가 씀
- 예비 머신: `BUILD_AGENT_<별칭>_<이름>_HOST`, `_TOKEN` (예: `BUILD_AGENT_LINUX_W01_HOST`). 본체가 바쁘거나 꺼져 있으면 예비를 이름순으로 씀. 직접 지정 = `remote_build.mjs linux_w01 …`
- C# 릴리스는 대기 중인 Linux 머신에 템플릿을 분산하고 각 머신에서 편집기와 glue를 준비합니다.
- 우선순위: 환경 변수 → `BUILD_AGENTS_FILE` 또는 공용 머신 목록 → `.env` → `~/.config/godot-enhanced/agents.json`
- 토큰 = 에이전트 쪽 `~/.config/godot-enhanced/agent.env` 의 `BUILD_AGENT_TOKEN`
- 에이전트 설치: `curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/misc/scripts/setup_build_agent.sh | bash`
- macOS 에이전트 = launchd 데몬 (`/Library/LaunchDaemons`) → 부팅 때 시작, 로그인 불필요. 설치 때 sudo 한 번
- 기존 로그인 세션 에이전트 → 설치 명령 재실행으로 데몬 전환. sudo 없이 두려면 `BUILD_AGENT_LOGIN_ONLY=1`
- 에이전트 주소가 Tailscale 이면 Tailscale 도 시스템 데몬으로 떠야 로그인 없이 닿음
- GitHub 공용 러너 사용 안 함. 맥 에이전트 불통 시 = 켠 뒤 `npm run release -- <종류>` 재실행 (빠진 맥 자산만 빌드)
- 릴리스 노트·로그에 주소 안 남김 (노트 = "Built on a build agent")

C# 웹용 [Mono·CoreCLR 템플릿 빌드와 내보내기](patches/dotnet-web-runtimes.md)
