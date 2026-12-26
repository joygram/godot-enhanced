# godot-enhanced 소스 빌드

- 바로 설치(빌드 없이) = [설치 안내](README.md#install)
- 이 문서 = 소스에서 엔진 빌드: 원클릭 명령, 수동 단계, 원리
- C# 웹용 [Mono 템플릿 빌드와 내보내기](patches/dotnet-web-runtimes.md)

로컬 빌드와 게임 내보내기는 한 대의 컴퓨터에서 진행할 수 있습니다. 빌드 에이전트나 원격 서버를 설정할 필요가 없습니다.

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
- 검증 = Python Playwright와 Chromium 설치 후 저장소 루트에서 `python misc/scripts/agent_tests/web_release_protection.py <.NET 편집기> <web_mono_release.zip>` 실행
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

C# 브리지 규격을 변경할 때는 먼저 `ENHANCED_VERSION`을 올리고 편집기, 글루, SDK, API DLL과 템플릿을 같은 버전으로 빌드해요. 이미 등록한 제품 버전에 다른 브리지 지문을 넣으면 빌드가 중단돼요. 새 버전의 `modules/mono/SdkPackageVersions.props`에서 `GodotEnhancedBinding`을 확인하고 `-abi-` 앞의 식별자와 뒤의 지문을 `modules/mono/binding_versions.json`에 새 항목으로 등록해요. 이전 항목은 보존해요. `python misc/scripts/check_ge_sdk_version.py <이전_API_DLL_경로>`로 새 패키지와 이전 DLL 거부를 확인해요.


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
5. 최적화 검증을 마치고 `npm run release`로 세 제품을 같은 커밋에서 빌드하고 공개해요.
6. 사용자 쪽 = install 명령 재실행 → 최신 릴리스

- 편집기만: `npm run build && npm run install:local`
- C#: `npm run build:csharp && npm run install:local:csharp`
- 로컬 설치 ↔ 릴리스 설치 = 같은 명령 `godot-enhanced`, 마지막 실행한 쪽이 연결됨

### Godot 4.8 로컬 검증

1. `npm run local`로 편집기와 웹 템플릿 4종을 빌드합니다. `godot-enhanced --version`과 템플릿 폴더의 Enhanced 버전이 같아야 합니다. Git 해시가 없는 소스 빌드도 마지막 버전 숫자를 유지합니다.
2. 로컬 편집기 경로를 `GDX_ENGINE`으로 지정하고 `node misc/gdx/test/run.mjs`로 데스크톱 명령을 검사합니다.
3. 정적·dlink 각각 스레드 사용과 미사용으로 Web 내보내기를 실행합니다. 정적 빌드에서는 내장 SQLite로 DB를 열고 조회합니다. dlink에서는 브라우저가 `.side.wasm`을 정상적으로 불러오는지 확인합니다.
4. 실제 게임의 진입과 저장 복원, 브라우저 부팅을 확인합니다. C# 편집기와 웹 키트는 별도 빌드입니다.

### Unified release version

The current release pairs Godot 4.8.0 with Enhanced 1.7.7. Use `npm run release:versions` to compare published tags, drafts, commits and required assets. The historical installer mapping for editor 1.3.0 remains available to existing users.

## 5. 릴리스 (관리자)

1. `version.py`와 `ENHANCED_VERSION`으로 세 제품의 공통 버전을 정한다. 편집기와 템플릿에 기능 변경이 많으면 마이너를 올린다. 이전 배포 대비 변경 목록은 `npm run release -- --plan 4.8.0-1.2.0`으로 확인한다. 변경 경로가 없는 제품도 새 버전으로 빌드한다.
2. [최적화 TODO](TODO.md)에서 검증 근거를 남기고 [변경 이력](ENHANCED_HISTORY.md)을 갱신한다. 공식 배포 전용 Windows PC에서 DeukBuilder와 Linux·macOS 작업자를 확인한다. `dbuilder run release-all linux --dry-run`으로 실행 계획과 커밋을 대조한다.
3. 깨끗한 main에서 `dbuilder run release-stage linux --dry-run`으로 확인하고 `dbuilder run release-stage linux`로 초안만 준비한다. DeukBuilder가 한 번 조정 스크립트를 실행하고 기존 플랫폼별 에이전트에 작업을 분배한다. Windows 작업은 조정 PC에서 수행한다. 실패하면 같은 커밋에서 재실행한다. 다른 커밋의 초안과 공개 자산을 섞지 않는다.
4. 초안에서 설치·실행 테스트를 통과하면 같은 커밋에서 `npm run release`를 실행한다. 세 초안의 필수 ZIP 16개와 커밋을 확인한 다음 C# 키트, 웹 템플릿, 에디터 순으로 공개한다. GitHub는 태그를 개별 공개하므로 도중 실패하면 같은 커밋으로 재시도한다. `npm run release:check`로 세 제품의 공개 상태까지 검사한다.
5. 통과 후 소비 프로젝트의 편집기·템플릿·키트·SDK·설치 잠금값을 한 변경으로 교체한다. 새 설치와 캐시 재사용 경로에서 로드 버전을 확인한다.

| 릴리스 | 자산 | 빌드 위치 |
|---|---|---|
| `editor-<버전>` | Windows·Linux x86_64·arm64, macOS universal | 이 PC, linux, mac |
| `web-template-<버전>` | 웹 템플릿 4종 | linux |
| `dotnet-web-<버전>` | C# 웹 템플릿 4종 + 키트 3종 | linux, mac, 이 PC |

### 공식 릴리스용 원격 빌드 (관리자 전용)

여기부터는 GE 관리자가 여러 운영체제의 배포 파일을 준비할 때 사용하는 절차입니다.
일반 사용자는 이 절을 건너뛰세요.

아래 명령으로 각 에이전트의 대기 상태를 확인합니다. 원격 작업에는 같은 검증 커밋을 지정하고, Linux x86_64·arm64와 macOS arm64·x86_64를 각각 빌드합니다. macOS는 두 결과를 합쳐 universal 앱을 만듭니다.

```sh
node misc/scripts/remote_build.mjs linux --status
node misc/scripts/remote_build.mjs mac --status
```

- 원격 빌드 = 빌드 에이전트(`misc/scripts/build_agent.mjs`)에 HTTP 로 요청, SSH 없음
- 관리자는 등록된 에이전트의 주소와 토큰을 로컬에만 보관합니다. 아래는 환경 변수 설정 예시입니다.

```ini
BUILD_AGENT_LINUX_HOST=<linux 에이전트 주소>
BUILD_AGENT_LINUX_TOKEN=<토큰>
BUILD_AGENT_MAC_HOST=<mac 에이전트 주소>
BUILD_AGENT_MAC_TOKEN=<토큰>
# BUILD_AGENT_PORT=8790
```

- 키 = `BUILD_AGENT_<별칭>_HOST`·`_TOKEN`. 별칭 `linux`·`mac` = 릴리스 스크립트가 씀
- 예비 머신: `BUILD_AGENT_<별칭>_<이름>_HOST`, `_TOKEN` (예: `BUILD_AGENT_LINUX_SECONDARY_HOST`). 본체가 바쁘거나 꺼져 있으면 예비를 이름순으로 씀. 직접 지정 = `remote_build.mjs linux_secondary …`
- C# 릴리스는 대기 중인 Linux 머신에 템플릿을 분산하고 각 머신에서 편집기와 glue를 준비합니다.
- 우선순위: 환경 변수 → `BUILD_AGENTS_FILE` 또는 공용 머신 목록 → `.env` → `~/.config/godot-enhanced/agents.json`
- 토큰 = 에이전트 쪽 `~/.config/godot-enhanced/agent.env` 의 `BUILD_AGENT_TOKEN`
- 에이전트 설치: `curl -fsSL https://raw.githubusercontent.com/joygram/godot-enhanced/main/misc/scripts/setup_build_agent.sh | bash`
- macOS 에이전트 = launchd 데몬 (`/Library/LaunchDaemons`) → 부팅 때 시작, 로그인 불필요. 설치 때 sudo 한 번
- 기존 로그인 세션 에이전트 → 설치 명령 재실행으로 데몬 전환. sudo 없이 두려면 `BUILD_AGENT_LOGIN_ONLY=1`
- 에이전트 주소가 Tailscale 이면 Tailscale 도 시스템 데몬으로 떠야 로그인 없이 닿음
- GitHub 공용 러너 사용 안 함. 맥 에이전트 불통 시 = 켠 뒤 `npm run release` 재실행 (빠진 맥 자산만 빌드)
- 릴리스 노트·로그에 주소 안 남김 (노트 = "Built on a build agent")
