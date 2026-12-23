# LCB Chess 프로젝트 뼈대

직접 만드는 것은 전부 `Assets/_Project` 아래에 둔다. 템플릿 파일이나 서드파티 에셋과 섞이지 않게 하기 위해서다.

## 폴더

| 폴더 | 내용 |
|---|---|
| `Art/Sprites`, `Art/Tiles` | 스프라이트, 보드 바닥 타일 |
| `Art/Characters` | 캐릭터 원본. 파츠별 레이어로 나눈 `.psb`를 PSD Importer로 가져와 Skinning Editor에서 본을 심는다 |
| `Audio` | 효과음, 음악 |
| `Data` | ScriptableObject 에셋 (유닛, 시너지, 적 편성, 설정). 메뉴로 만든다 |
| `Prefabs` | 유닛과 UI 프리팹 |
| `Scenes` | 씬 |
| `Scripts/Core` | 유니티에 의존하지 않는 순수 C#. 게임 규칙 전부가 여기 있다 |
| `Scripts/Core/Data` | 데이터 타입(유닛, 스킬, 효과, 시너지, 경제, 적 편성)과 기본 콘텐츠 |
| `Scripts/Core/Combat` | 전투 시뮬레이션, 시너지 계산 |
| `Scripts/Core/Run` | 런 한 판의 규칙: 골드, 상점, 벤치, 합성, 레벨, 노드 맵, 정산, 보상 |
| `Scripts/Game` | 유니티 쪽 코드. 화면과 입력만 맡는다 (`Data` 에셋 정의, `Board`, `View`, `UI`, `Flow`) |
| `Resources/Fonts` | 실행 중에 불러오는 한글 폰트(나눔고딕, OFL 라이선스) |
| `Editor` | 에디터 전용 도구. 웹 빌드 설정, 씬 준비, 기본 콘텐츠 에셋 생성 메뉴 |
| `Tests/EditMode` | Core 단위 테스트 (Window > General > Test Runner) |

## 규칙

- `Scripts/Core`는 `UnityEngine`을 참조할 수 없다(asmdef에서 막아 둠). 전투 결과가 화면이나 프레임 속도에 좌우되지 않게 하기 위해서다.
- 전투 로직에서는 `float`, `UnityEngine.Random`, `System.Random`을 쓰지 않는다. 정수와 `DeterministicRng`만 쓴다.
- 화면 연출은 `CombatSimulation.Events`를 읽어서 재생한다. 연출이 로직을 바꾸지 않는다.
- 골드, 상점, 합성, 배치 같은 규칙은 `RunSession`(Core)에만 둔다. 유니티 쪽은 `GameFlowController`를 거쳐 조작을 넘기고, `StateChanged`가 오면 `RunSession`을 다시 읽어 그린다. 나중에 서버가 같은 Core 코드를 돌릴 수 있게 하기 위해서다.
- 조작이 규칙에 막히는 것은 예외가 아니라 `ActionResult` 값으로 돌려준다.
- 헥스는 pointy-top, 오프셋은 odd-r (홀수 행이 오른쪽으로 반 칸). 0행이 플레이어 쪽 맨 아래다.

## 웹 빌드 (메인 타깃)

이 게임의 메인 타깃은 브라우저(Unity Web 빌드)다. 아래는 처음부터 지키는 규칙이다.

### 빌드 설정

- 설정은 메뉴 **LCB Chess > Apply Web Release Settings**로 적용한다. `ProjectSettings.asset`을 직접 고치지 않는다. 적용된 값은 Console에 찍힌다.
- 적용되는 값: Brotli 압축, Decompression Fallback 끔, 엔진 코드 스트리핑, Managed Stripping High, IL2CPP Optimize Size, Data Caching 켬, 예외는 Explicitly Thrown Only, 디버그 심볼 끔, WebAssembly 2023, 코드 최적화 Disk Size with LTO.
- 코드 최적화 값만 `Library`에 저장돼서 Git으로 안 넘어간다. PC를 바꾸거나 CI에서 빌드할 때는 메뉴를 다시 실행한다.
- Brotli는 HTTPS이고 서버가 `Content-Encoding: br` 헤더를 보내 줄 때만 동작한다. 헤더를 못 건드리는 호스팅이면 `Editor/WebBuildSettings.cs` 맨 위의 상수를 Gzip으로 바꾼다. `.wasm`은 `Content-Type: application/wasm`으로 내려가야 한다.
- WebAssembly 2023은 최신 브라우저가 필요하다. 오래된 브라우저까지 받아야 하면 `wasm2023`을 끈다.

### 코드

- 스레드를 쓰지 않는다. `System.Threading.Thread`, `Task.Run`, 스레드 풀에 기대는 코드는 웹에서 돌지 않는다. 기다려야 하면 코루틴이나 `Awaitable`을 쓴다.
- 전투 시뮬레이션은 메인 스레드에서 돈다. 한 프레임에 몰아서 돌리는 틱 수에 상한을 둔다(`GameFlowController.MaxStepsPerFrame`).
- 예외를 흐름 제어에 쓰지 않는다. 던지는 예외는 버그를 알리는 용도로만 둔다.
- 리플렉션으로 타입을 이름으로 찾는 코드는 스트리핑에 잘려 나간다. 꼭 필요하면 `link.xml`로 보존한다.
- `Application.targetFrameRate`를 건드리지 않는다. 기본값(-1)으로 두면 브라우저가 프레임을 조절한다.
- 소켓(UDP, TCP)은 못 쓴다. 네트워크는 `UnityWebRequest`와 WebSocket만 쓴다. 멀티플레이를 붙이면 WebSocket 트랜스포트로 간다.
- 파일 시스템에 저장하지 않는다. 설정 같은 가벼운 값만 `PlayerPrefs`에 두고, 진행 데이터는 서버에 둔다.
- 클라이언트는 조작될 수 있다고 가정한다. 전투 결과는 서버에서 같은 `Scripts/Core` 코드와 같은 시드로 다시 돌려 검증할 수 있게, Core는 계속 유니티와 분리해 둔다.

### 에셋

- 첫 다운로드는 30MB 아래를 목표로 한다. 유닛 아트와 사운드는 나중에 Addressables로 빼서 필요할 때 받는다.
- 텍스처와 메시의 Read/Write Enabled를 끈다. 켜면 메모리에 한 벌 더 올라간다.
- 스프라이트는 Sprite Atlas로 묶고 아틀라스 한 장은 2048 이하로 한다. 모바일 브라우저는 메모리 한도가 빡빡하다.
- 유닛 한 기의 본 수를 적게 유지한다. 화면에 유닛이 많을 때 본 변형 비용이 커진다.
- 오디오는 Vorbis로 압축하고 효과음은 모노로 한다. 믹서 이펙트는 웹에서 동작하지 않는다.
- 확인은 항상 브라우저에서 한다. 에디터 Play 모드는 브라우저 성능을 대신하지 못한다. Chrome과 Safari 둘 다 본다.

## 캐릭터 애니메이션 (Unity 2D Animation)

- 패키지는 템플릿에 이미 들어 있다: 2D Animation, 2D PSD Importer. 따로 설치할 것 없음.
- 원본은 `.psb`로 저장한다(포토샵에서 Large Document Format, 클립 스튜디오나 크리타도 가능). 파츠마다 레이어를 나눈다.
- `.psb`를 `Art/Characters`에 넣고, Sprite Editor > Skinning Editor에서 본, 메시, 웨이트를 잡는다.
- 임포트된 `.psb`를 씬에 끌어다 놓으면 본과 `Sprite Skin`이 붙은 계층이 생긴다. 여기에 `Animator`와 `Sorting Group`을 붙여 `Prefabs/Units`에 프리팹으로 저장하고, `UnitDefinition`의 View Prefab에 연결한다. 비워 두면 색깔 원으로 그린다.
- 애니메이션은 Animation 창에서 본을 키프레임으로 찍어 `.anim`으로 만든다. 클립 이름은 유닛끼리 통일한다(Idle, Move, Attack, Death).
- 피벗은 발밑에 둔다. Y축 정렬이 발 위치 기준으로 되게 하기 위해서다.
- 표정이나 무기 교체는 Sprite Library와 Sprite Resolver를 쓴다.

## 게임 규칙 요약 (첫 목표 지점)

- 싱글 로그라이크. 3층이고 층마다 일반 전투 4번 뒤에 보스 1번. 마지막 보스를 잡으면 승리, 체력이 0이 되면 패배.
- 전투마다 2~3개 노드 중 하나를 고른다. 적 편성은 손으로 짠 데이터다.
- 준비 단계에는 시간 제한이 없다. 상점에서 사고, 벤치에서 보드로 끌어다 놓고, "전투 시작"을 누른다.
- 같은 유닛 같은 성급 3기가 모이면 자동으로 합쳐진다(최대 3성). 보드에는 레벨만큼만, 같은 수감자의 인격은 하나만 올릴 수 있다.
- 유닛은 공격하거나 맞으면 마나가 차고, 가득 차면 스킬을 쓴다.
- 공격 유형은 참격, 관통, 타격. 유닛마다 유형별로 취약(피해 150%), 보통, 내성(피해 50%)이 있다.
- 상태 이상은 중첩 수 하나로 센다. 화상(1초마다 피해), 출혈(공격할 때 피해), 진동(진동 폭발을 맞으면 멈춤), 호흡(치명타 확률)이 구현돼 있고, 파열, 침잠, 충전은 쌓이기만 한다.
- 시너지는 소속(피쿼드호, 쐐기 사무소, 새벽 사무소, 해결사)과 키워드(화상, 출혈, 진동, 호흡). 유닛 하나가 소속을 여러 개 가질 수 있다.
- 스킬과 시너지 효과는 전부 "언제 + 누구에게 + 무엇을" 조합의 데이터(`EffectData`)다. 새 효과 종류가 필요할 때만 `CombatSimulation.ApplyAction`에 코드를 더한다.
- 수치는 전부 임시값이다. 인격 9종의 내성만 원작 위키 값을 옮겼다.

## 처음 돌려 보기

1. Window > TextMeshPro > Import TMP Essential Resources를 한 번 실행한다. 안 하면 글자가 나오지 않는다.
2. 아무 씬이나 열고(템플릿의 SampleScene이면 된다) 메뉴 **LCB Chess > Set Up Game Scene**을 실행한다. 씬에 `Game` 오브젝트가 생긴다.
3. Play를 누른다. 보드, 유닛, HUD는 실행할 때 코드가 만든다.
4. 수치를 인스펙터에서 고치고 싶으면 메뉴 **LCB Chess > Create Default Content Assets**를 실행한다. `Data` 아래에 유닛, 시너지, 적 편성, 설정 에셋이 생기고 `Game` 오브젝트에 연결된다. 이 에셋이 없으면 코드에 들어 있는 기본 콘텐츠(`DefaultContent`)로 돈다.
5. 데이터를 고친 뒤에는 **LCB Chess > Validate Content**로 빠진 곳이 없는지 확인한다.

조작: 상점 카드를 누르면 구매. 유닛을 끌어서 보드나 벤치에 놓으면 이동, 상점 패널에 놓으면 판매. 유닛이나 카드에 포인터를 올리면 오른쪽에 정보가 뜬다. 오른쪽 위 버튼으로 전투를 2배속으로 볼 수 있다.

같은 판을 다시 보려면 `Game` 오브젝트의 Fixed Seed에 Console에 찍힌 시드를 넣는다.
