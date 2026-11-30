# XPproject

Unity 6000.3.11f1의 횡스크롤 낚싯대 액션 프로토타입입니다.

## 실행

Unity Hub에서 이 폴더를 열고 `낚싯대 전투 > 전투 씬 열기`를 선택한 뒤 Play합니다.
실행 씬: `Assets/Externals/Scenes/FishingPrototype.unity`.

## 개발

- [팀 규칙](AGENTS.md)
- [브랜치·PR·커밋 흐름](Docs/TeamWorkflow.md)
- [1차 스프린트](Docs/Sprint-01.md)
- [게임 텍스트 CSV](Assets/Externals/Resources/Data_CombatText.csv)

처음 복제한 뒤 `git config core.hooksPath .githooks`를 실행합니다.
검사 메뉴: `낚싯대 전투 > 검사 실행`.
플레이어 공격/포획은 스탯 SO를 읽으며, 표시 문구는 Data_CombatText.csv에서 관리합니다.
조작: A/D 이동, W 점프, 좌클릭 채찍, 우클릭 연결 → 다시 우클릭 당기기, 포획 후 좌클릭 지상 내려찍기 / 우클릭 투척, R 현재 맵 재시작.

## 에셋 폴더

게임 에셋은 `Assets/Externals` 아래에서 종류별로 관리하며, URP 렌더링 설정은 `Assets/Settings`에 둡니다.

- `Scripts` / `Scripts/Editor`: 런타임 코드 / 에디터 도구·검사
- `Scenes`, `Prefabs`: 편집 씬과 프리팹
- `Textures/Combat`, `Materials`, `Sounds`: 전투 이미지·머티리얼·효과음
- `Data/Stats`: 스프레드시트에서 가져온 스탯 SO
- `Resources`: 이름으로 로드하는 CSV와 UI 폰트
- `Models`, `Shaders`: 모델·셰이더

`.meta` 파일을 함께 이동해 GUID를 유지합니다. `Resources` 내부 파일 이름은 런타임 로딩 키이므로 변경하지 않습니다.


## 2026-11-18 개정 전투 기획

- [플레이어 기획서](https://app.notion.com/p/41b52b58f2b0801bb486c50ed70cc4bf)
- [사천당가 적 기획서](https://app.notion.com/p/41b52b58f2b08078b81fde508a85ed7e)

### 플레이어

기본 채찍은 최소·최대 거리로 전개 거리를 제한하고, 거리 비율로 전체 공격 시간을 보간합니다. 준비 시간은 고정이며 전개·회수 시간이 변합니다. 완전 전개 시 낚싯줄 전체의 캡슐 영역을 한 번 검사합니다. 타격 후 들어온 적은 맞지 않으며 연속 클릭으로 공격이 초기화되지 않습니다. 공격 종료 전에는 다른 낚싯대 기술을 시작할 수 없습니다.

포획은 우클릭 연결 → 새 우클릭으로 당기기 → 기본 포획 위치 도착 순서입니다. 홀드 시간과 진행도 게이지는 없습니다. 최초 catchRange 내에서 커서가 본체/타겟팅 콜라이더 안에 있는 대상만 선택합니다. 본체까지 최단 거리를 비교하고, 겹친 본체는 SpriteRenderer의 정렬 레이어·순서와 카메라 깊이를 비교합니다. 현재 직교 2D 카메라 기준이며 향후 원근 2.5D 전환 시 화면 공간 투영 판정을 조정해야 합니다.

포획 완료 전 좌클릭, 연결 후 입력 시간 초과, 화면 이탈, 물리 피격, 대상 제거 시 취소합니다. 연결 후 catchRange 이탈은 취소하지 않습니다. 이동·점프·독 피해는 취소하지 않으며, 완료된 포획은 물리 피격에도 유지합니다. 취소 클릭은 기본 공격을 동시에 발생시키지 않습니다.

잡은 대상은 플레이어 뒤쪽에 holdDistance만큼 떨어져 holdHeight 높이로 떠 있습니다. 플레이어가 돌아서면 둥실거리며 반대편으로 따라오고, 멈추면 뒤쪽에 머뭅니다. 내려찍기는 지상 좌클릭이며 주변 적만 slamRange로 보정합니다. 잡힌 적 120%, 맞은 적 110% 피해 후 살아 있으면 기본 포획 위치로 돌아옵니다. 수리검은 내려찍기 대상이 아닙니다.

우클릭 투척은 낮은 포물선으로 목표 위치를 보정합니다. 최초 적/지형 충돌만 피해를 주며 살아 있는 적은 착지 후 행동을 재개합니다. 오브젝트는 canCatch/breakOnSlam/breakOnThrow로 설정하고 체력으로 파괴하지 않습니다. 전투 맵에는 호리병을 배치하지 않습니다.

수리검은 커서 타겟팅 후 우클릭 한 번으로 즉시 포획합니다. 이후 새 좌클릭 또는 우클릭으로 속도 2배, 피해 1.5배로 던집니다. Q 자동 반격과 Q 배지는 제거했습니다.

### 적과 중독

독가스병은 detectionRange 진입 후 추적 → 준비 → 고정 방향 분사 → 대기를 반복합니다. 수리검병은 최초 maxKeepDistance 진입 전 대기하고, 이후 최소·최대 거리 사이를 유지합니다. 준비 이후 범위를 벗어나도 공격을 계속하며 수리검은 발사 순간의 위치를 조준합니다.

기본 채찍 피격은 hitStunTime 동안 행동과 시간 진행을 보존하여 정지합니다. 추가 피격은 경직을 연장하지 않고 넉백도 없습니다. 낚싯줄 연결은 행동을 초기화하고 독가스 분사를 중단합니다. 이미 발사된 수리검과 적용된 중독은 유지합니다. 일반 이동 중인 적은 서로 간격을 조절하며 몸체가 겹쳐도 밀리지 않습니다. 적을 잡으면 대상이 포획 위치 주변에서 천천히 흔들리며 이동을 따라옵니다. 돌도 같은 방식으로 움직입니다. 적을 다른 적에게 던지면 첫 충돌에서 피해를 줍니다.

중독 상태는 poison/normal입니다. 중독 피해는 일반 피격 무적·hitLock을 발생시키거나 영향을 받지 않습니다. 감속은 moveSpeed × (1 - moveSpeedReduction)이며 중첩하지 않습니다. refreshDurationOnContact가 false면 중독 중 재접촉해도 갱신하지 않습니다. 만료 후 계속 접촉하면 새 중독을 적용합니다. 프레임 지연 시 만료 전 틱을 합산합니다.

### 데이터와 임시값

플레이어 및 적의 CombatStatDefinition을 기존 시트 가져오기에서 갱신합니다. 새 열이 없는 기존 시트도 명시적인 임시 기본값으로 읽습니다. hp/attack/defense/moveSpeed 및 원래 값은 보존하며 방어력 피해 공식은 기획 미정이라 적용하지 않습니다. SO가 연결된 새 필드는 SO 값이 인스펙터 기본값보다 우선합니다.

| 위치 | 추가 필드와 임시 기본값 |
| --- | --- |
| 플레이어 SO | minAttackRange 2, maxAttackRange 10, minAttackTime 0.35초, maxAttackTime 0.8초 |
| 플레이어 SO | catchInputTimeout 2초, holdDistance 2.5, holdHeight 1, slamRange 4, throwAngle 60, throwRange 10 |
| 플레이어 SO | jumpPower 10.5, invulnTime 0.5초, hitLock 0.15초 |
| 적 SO | hitStunTime 0.18초, detectionRange 12, attackRange 4, attackWindupTime 0.6초, attackRecoveryTime 1.5초, sprayDuration 2초, gasRange 4, minKeepDistance 3, maxKeepDistance 5 |
| 낚싯대 프리팹 | lineSpeed 24, pullSpeed 12, throwSpeed 12, throwArcHeight 0.7, throwRecoveryTime 0.2초, thrownSelfDamage 12, thrownHitDamage 11 |
| 적 프리팹 | separationDistance 1.2, separationSpeed 1.5 |
| 독가스 프리팹 | damagePerTick 4, damageTickInterval 0.5초, poisonDuration 4초, moveSpeedReduction 0.4, refreshDurationOnContact 켬 |
| 수리검 프리팹 | attackDamage 20, flySpeed 10 |

holdDistance/slamRange는 catchRange와 독립적입니다. catchHold, shurikenCounterRange, shurikenCounterMotionTime은 더 이상 사용하지 않습니다. 독가스·수리검·오브젝트의 별도 테이블 가져오기는 데이터 담당자가 기존 프리팹 필드와 연결할 수 있도록 유지했습니다. 원본 온라인 시트는 수정하지 않았습니다.

미정인 기술 장착 UI, 추가 기술, 회피, 보스, 방어력 공식은 구현 범위에서 제외합니다. 기존 Build.zip은 이번 소스 변경과 별개인 이전 빌드입니다.


## WF 아트와 ProPixelizer

- 아트 패키지: `Assets/Externals/Models/WF` (원본 GUID 유지).
- 데모 씬: `Assets/Externals/Models/WF/WF.unity`. 기존 전투 씬의 플레이어/적 모델 교체는 별도 작업입니다.
- ProPixelizer 2.0.3: `WF/Addon/ProPixelizer`. 외부 패키지 내부 구조는 유지하고 Utils.PackageLocation만 배치 경로에 맞췄습니다.
- `Assets/Settings/PC_Renderer.asset`의 SSAO 다음에 ProPixelizer Render Feature 등록. PC_RPAsset의 MSAA 비활성, Depth Priming 비활성, Render Graph 활성 설정을 사용합니다. Mobile 렌더러에는 적용하지 않았습니다.
- 픽셀 효과는 제공된 ProPixelizer 머티리얼/카메라 설정을 사용합니다. 기능 등록만으로 기존 게임의 모델이나 애니메이션이 교체되지는 않습니다.


### 전투 씬 아트 적용 (2026-11-23)

`FishingPrototype.unity`에서 WF 배경과 FisherMan 모델을 사용합니다. 배경은 `Prefab_WFBackground.prefab`, 플레이어 외형은 `Prefab_Player.prefab/Model_FisherMan`에서 편집합니다. Level 프리팹에서 길과 소품, 맵 입구·출구를 편집합니다. 이전 전투 게이트와 고정 웨이브 마커는 제거했습니다.

플레이어는 기존 Rigidbody2D/Collider2D를 유지하며 3D 모델은 외형만 담당합니다. 모델에 애니메이션 클립이 없어 기본 자세로 이동하며 좌우 회전, 피격 깜빡임, 사망/부활 표시를 연결했습니다. Z 스케일은 1로 수정하고 모델 아래에서 비율을 보정합니다. WF 배경은 전투 구간에 맞춰 반복 배치하고 하나의 넓은 수면에서 실시간 물 반사를 사용합니다. 원본 WF 데모는 그대로 유지합니다.

외형 회귀 검사: `낚싯대 전투 > 플레이어 아트 연결 검사`.

카메라는 Perspective, 시야각 60도, Z=-10으로 설정합니다. 커서는 카메라 레이와 전투 평면 Z=0의 교점으로 변환합니다. 전투 배경은 원본 Water 머티리얼과 PlanarReflection, Volume_WF 후처리, 카메라 전경 식생을 사용합니다. 수면 자체는 반사 대상에서 제외합니다. 카메라 높이는 지형 이동량에 맞춘 -0.775이며 원본 씬의 지면 대비 구도를 유지합니다.

독가스병·수리검병도 WF Enemy 모델을 사용합니다. 각 적 프리팹의 Model_Enemy에서 외형을 편집하며, 기존 크기 차이·독주머니·공격 지점·2D 충돌은 유지합니다. 모델은 기본 자세이며 방향 회전, 피격 깜빡임, 사망/부활 표시를 연결했습니다. 이름/체력바를 모델 머리 위로 배치했습니다.


## 연속 진행 프로토타입

- `FishingPrototype`의 오른쪽 출구를 지나면 `Road_02`, 다시 오른쪽 끝에 도달하면 `FishingPrototype`으로 이동합니다. 동일한 WF 배경을 재사용하는 두 씬을 반복합니다. 적을 모두 처치할 필요는 없습니다.
- 입구 X=-8, 출구 X=44. `Prefab_Level`의 `Point_MapEntry`/`Point_MapExit`에서 편집합니다. 다음 씬은 각 씬의 StageDirector.nextScene과 Build Settings에 연결합니다.
- 적은 플레이어 앞 14유닛에서 예고 1.2초 후 나타나며, 출현 사이에 2초 대기합니다. 독가스병/수리검병을 번갈아 출현시키고 동시 생존은 최대 4명입니다. 플레이어가 예고 지점에 접근하거나 지나면 새 위치에서 다시 예고합니다. 출구 근처에는 강제로 출현시키지 않습니다. 뒤로 20유닛 이상 멀어진 적은 포획/투척 중이 아니면 정리합니다.
- 다음 맵에는 현재 체력을 이어가고 포획/투사체/독가스는 이전 씬과 함께 정리합니다. 사망하면 현재 맵 입구에서 체력을 회복하고 출현을 다시 시작합니다. R은 현재 맵 재시작이며 기존 F 저장·회복/F9 불러오기는 제거했습니다. 이전 TangCheckpoint 저장값은 사용하지 않습니다.
- 바닥에 있거나 포획 중인 돌은 적의 이동을 막지 않습니다. 던지면 첫 충돌까지 적에게 명중할 수 있습니다. 플레이어 통행은 프리팹의 `blocksPlayerMovement`에서 조정합니다.

독가스병·수리검병도 플레이어와 몸체 충돌을 제외해 서로 밀지 않고 통과합니다. 공격 피해·피격 넉백·포획·적끼리의 충돌/간격 유지는 기존대로 동작합니다.

## 낚시와 물고기 장착

`FishingPrototype`과 `Road_02`의 기본 지면에서 Space로 낚시를 시작하고 입질 안내가 뜨면 다시 Space를 누릅니다. 이동은 A/D, 점프는 W, 취소는 Esc입니다. 성공과 시간 초과는 미끼를 하나씩 소모합니다. 피격 취소와 직접 취소는 미끼를 보존합니다.

Tab으로 가방을 열면 게임이 멈춥니다. 물고기 선택 후 장착 버튼을 누르거나 원하는 퀵슬롯을 클릭해 등록합니다. 빈칸을 선택하고 퀵슬롯을 클릭하면 등록이 해제됩니다. 1~5키로 장착하거나 해제합니다. 미끼는 가방 상단에서 클릭하거나 B로 순환합니다. 맵을 넘어갈 때 장착물, 가방, 미끼, 퀵슬롯을 이어갑니다.

물고기 전투 수치·출현 확률과 기본 미끼 소모량은 노션의 ‘엑셀 시트’에 연결된 Google Sheets에서 편집합니다. Unity 에디터에서 플레이 중 약 5초 간격으로 자동 조회합니다. 변경된 값은 현재 가방·장착 물고기와 다음 추첨에 적용됩니다. 현재 내구도는 새 최대값까지만 유지하며 이미 시작한 낚시는 시작 시의 미끼 비용을 사용합니다. 가져오기 실패 시 마지막 정상값으로 계속 플레이합니다. 수동 갱신은 XP → 낚시 → 물고기·미끼 시트 가져오기에서 할 수 있습니다. 시트에 없는 입질·복귀 시간과 시작 미끼 수량은 `Assets/Externals/Resources/Data_FishingBalance.asset`에서 편집합니다. 지면에 `FishingZone`을 붙이면 낚시를 허용하며 트리거에 붙이면 특수 구역으로 사용합니다. `Prefab_Hud`가 참조하는 `FishingHud.uxml` 및 `FishingHud.uss`에서 HUD와 인벤토리를 편집합니다.
플레이어의 낚싯줄 시작점은 손에 든 FisherStick 모델의 자식 Point_RodTip에서 편집합니다. 줄은 모델 끝에서 찌의 고리까지 이어지며 이동과 장력에 따라 휘어집니다. 찌는 캐스팅할 때 포물선을 그리고 입질이 오면 아래로 잠깁니다.

로컬 Unity 에디터 연동에는 MCP for Unity 10.3.0을 사용합니다. Codex 클라이언트 설정은 PC별로 적용하며, 이 프로젝트에서 검증한 연결 방식은 stdio입니다.

Tab으로 가방을 연 뒤 물고기를 우클릭하면 장착하거나 해제합니다. 가방 칸끼리 드래그하면 묶음 위치가 바뀝니다. 물고기는 장착 칸이나 단축 슬롯에, 미끼는 사용 미끼 칸에 놓을 수 있습니다. 단축 슬롯을 가방으로 끌면 단축 등록을 해제합니다.

WF 전투 이펙트는 우클릭으로 찌가 대상에 걸리는 위치, 내려찍기의 첫 명중 또는 바닥 착지 위치, 수리검병과 독가스병이 공격하기 직전 손에 든 수리검 끝, 적 독가스 범위에서 재생합니다. 각 연출은 Externals/Prefabs의 CaptureImpact, SlamImpact, AttackTwinkle, PoisonSpray 프리팹에서 편집합니다.

독가스병은 분사구에서 조준 방향으로 WF 예시 씬의 연기를 내보냅니다. 연기 크기는 분사 거리, 재생 속도는 분사 시간에 맞춰집니다.

내려찍기는 잡고 있는 위치에서 대상을 살짝 뒤로 들어 올린 뒤 목표를 향해 내리칩니다. 타격 후 살아 있는 대상은 줄에 매달린 위치로 부드럽게 돌아옵니다.

게임 텍스트는 DOSGothic을 기본으로 사용합니다. UI Toolkit에서 제목에는 heading 클래스를 붙여 DOSMyungjo를 적용합니다. 월드 공간 이름표와 새 UI 프리팹의 기본 글꼴도 DOSGothic입니다.

피그마 오른쪽 아래 UI spec의 한지 패널과 먹선 슬롯 이미지는 Assets/Externals/Textures/FishingUI에 있습니다. 체력바는 고정된 채움 이미지를 현재 체력만큼 왼쪽부터 표시합니다.
