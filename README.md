# AINPC — 귀환자의 수련록

천마를 쓰러뜨린 뒤 고향과 동료를 잃은 검객이 수십 년 후 다시 강호로 돌아오는 **2D 탑뷰 무협 액션 RPG 프로토타입**입니다. 플레이어와 내면의 존재가 몸의 조작권을 공유하고, 로컬 LLM 대화가 Mood와 조작권에 영향을 줍니다.

한신대학교 PD학기제 프로젝트 · 개발 김정현, 이정택.

> 상태 기준: 2026-09-20. 사천왕의 네 섬과 천마의 마지막 섬은 전체 이야기의 목표이며, 다섯 섬이 완성된 게임은 아닙니다. 우선 목표는 첫 섬에서 전투·성장·대화·선택·보스를 연결하는 짧은 데모입니다.

## 문서

- [비판점·개선안·담당별 실행계획](docs/DEVELOPMENT_REVIEW_AND_PLAN.md)
- [게임 기획서·단계별 제작계획·선택지](docs/GAME_DESIGN_AND_EXECUTION_PLAN.md)
- [1섬 제작 기획서·퀘스트표·보스 목표](docs/FIRST_ISLAND_PRODUCTION_PLAN.md)
- [이번 프로젝트 목표·마일스톤·우선순위](docs/GOALS_AND_MILESTONES.md)
- [게임 시작 프롤로그 시네마틱 기획](docs/PROLOGUE_CINEMATIC_PLAN.md)
- [RPG UI 사용법·검증](docs/RPG_UI.md)
- [Main 씬 수동 플레이 검사 기록지](docs/MANUAL_PLAYTEST.md)
- [마을·사냥터 4개·NPC·스토리 의뢰 연결](docs/HUB_STORY_CONNECTION.md)
- [사냥터 난이도·성장 보상·전투 측정](docs/HUNTING_BALANCE.md)
- [첫 보스 재의 왕·패턴·재도전·검증](docs/ASH_KING_BOSS.md)
- [동굴·후속 지역 틀과 현재 병합 범위](docs/STAGE_STRUCTURE.md)
- [MapGen_Village 마을 적용·동선·검증](docs/VILLAGE_MAP.md)
- [주민의 외지인 경계·주인공 반감과 AI 대화](docs/NPC_SOCIAL_PERSONA.md)
- [사망 복구·통합 저장 사용법](docs/RECOVERY_AND_SAVE.md)
- [자료구조·알고리즘 코드 설명](docs/RPG_CODE_EXPLAINED.md)
- [기존 2학기 계획 — 과거 분석과 일정](docs/2학기_개선계획.md)
- [연구 근거 — 측정값·연구 로그 형식·재현 방법](docs/RESEARCH_EVIDENCE.md)

## 현재 구현

- 동굴에서 낡은 검을 줍기 전에는 일반 검격·돌진 공격·공격 무공·AI 공격을 사용할 수 없다. 무기 장착을 기준으로 검사하며, 방어·회복 무공은 기존 규칙을 따른다. 아이템창은 `I` 또는 우측 아래 `아이템 [I]` 버튼으로 연다.
- 퀘스트를 수락하면 화면 상단에 현재 미완료 목표, 화면 안/가장자리에 목적지 방향과 거리가 표시된다. 첫 섬의 도착·토벌·조사·선택·보고 목표를 순서대로 안내하고 같은 씬의 사냥터 이동 문도 경유한다. 최단 경로 탐색이나 자동 이동은 아니다.

- 동굴 출구의 화면 전환이 끝나면 즉시 “살려 주세요!!” 자막을 한 번 표시한다. 음성은 재생하지 않으며, 이미 구조한 기록에서는 나오지 않는다.

- 동굴 밖 산길에서 소윤을 구하는 첫 전투 중 적과 처음 근접 조우하면 고정 내면 대화가 열린다. 끝까지 읽으면 약 10초간 어둠이 싸우며 주변의 붉은 인장 자리에서 산길 요물이 차례로 나타나고, 반환 뒤 소윤의 안전을 확인하고, 함께 산길을 내려가 마을 입구의 하연에게 인계한다. 그 뒤에 마을의 현묵과 대화한다. 슬롯별 한 번만 발생하며 모델 없이도 동작한다. 일반 전투는 압박 60부터 신뢰에 따라 강탈하거나 허락을 요청한다.

- 일반 검격·돌진·무공의 명중 효과와 액터 국소 정지, 벽을 통과하지 않는 적 밀림. 플레이어 피격 후 0.35초 무적·점멸, 공격 출처와 방향, 적 공격 위험 안내와 사망 원인을 표시한다.

- 오른쪽 위에 북쪽 고정 주변 미니맵과 금색 플레이어 위치 표시. 의뢰 목록은 지도 아래에 배치한다.

- 실제 Stage1 화면을 기준으로 한 먹색 소형 HUD. 체력·내력·경험치, Q·R·F·Z 무공 슬롯, 의뢰, 기록과 내면 대화 단축 버튼.

- 내면 대화 콘텐츠에 먹빛 실루엣 8프레임 반복 애니메이션을 표시한다. 플레이어의 보이는 키와 발 위치를 기준으로 오른쪽에 배치하고 먹 연기를 흘린다. 게임 시간이 멈춘 동안에도 재생하며 대화 오버레이와 함께 숨긴다.
- 내면 대화는 일반 맵을 가리는 불투명 먹회색 안개 배경과 하단 대화 띠에 어둠 초상·대사·입력창을 배치한다. InnerSilhouetteVerification.Run으로 중복 생성 방지, 시간 정지 중 재생, 오버레이 종료 시 숨김을 검사한다.

- 타이틀에서 빈 기록을 선택하면 8컷 그림과 한국어 회고 자막이 재생된 뒤 동굴에서 시작한다. 클릭·Enter로 다음, Esc로 건너뛰기.

- 심마록 도트풍 타이틀 화면의 게임시작·설정·나가기. 게임시작을 누르면 로고 아래 왼쪽 메뉴가 기록 3칸으로 바뀌고, 오른쪽 검객과 풍경이 계속 보인다. 게임 안에서도 저장 칸을 선택하며 사용 중인 칸은 덮어쓰기 확인을 거친다.

- 무료 에셋 Path of Adventure, SwordSoundPack, RPG Essentials의 BGM과 전투·무공·조작권 전환·메뉴 효과음을 연결했다. 음량은 기존 전체 소리 설정을 따른다. [사운드 구성과 남은 작업](docs/GAME_AUDIO.md).

- Stage1 마을은 MapGen_Village의 61채 건물·지형·소품을 사용하고, 기존 NPC·사냥터·보스·다음 지역 입구를 새 길 위에 연결한다.
- VillageCast 외형 20종으로 일반 주민 16명과 주요 NPC를 구분한다. 발이 고정된 12단계 호흡 대기 모션을 Stage1~4의 NPC에 직접 연결했으며 가까이서 E로 대화할 수 있다. 기존 Summer Village 에셋은 보존한다.

- 이동, 일반 공격, 충전 대시, 몬스터 전투.
- 체력·공격력·방어력·내력 투자, 레벨업, 성장 저장과 이전 저장 마이그레이션.
- 사망 화면과 재도전(R), 체크포인트 복귀, 플레이어·퀘스트·Mood 통합 저장.
- 검술·호신·내공의 9개 무공 노드와 월영참·금강호신·운기조식.
- 먹색 수련창의 왼쪽 메뉴·무공 아이콘·상세 설명, 명조체 제목과 고딕체 본문.
- 백발 무사 플레이어의 대기·이동·공격 에셋 연결과 초상 HUD.
- 액티브 무공의 검 휘두르기·호신·회복 시전 모션과 방향 검기·금빛 호신·옥색 회복 효과.
- 무공 이펙트에 청백색 겹검기·금빛 회전 인장·옥빛 연꽃·이기어검 검진과 검 궤적을 더했다. 시각 효과는 기존 공격 판정과 분리하며 종료·사망·비활성화 시 정리한다.
- 궁극기 이기어검: 검 5자루가 8초간 주변 적에게 고속 연격. Z 키와 별도 궁극기 슬롯.
- Mood와 전투 상태에 따른 플레이어/AI 조작권 전환.
- NPC/내면 대화, 로컬 LLM 스트리밍, 기억 검색. 첫 섬의 기억 파편 보고 뒤, 피난처의 다른 다친 주민 구조 결정 직전, 야영지 보고 뒤에 퀘스트 상황에 맞춘 내면 대화가 열린다.
- 첫 섬 퀘스트 데이터 9개와 진행·저장 시스템. 일부 완료 조건은 임시 트리거입니다.
- Main 마을의 현묵·하연과 별도 사냥터 4개를 잇는 의뢰 6개. 대화 확인, 토벌, 기억 파편 조사, 주민 구조, 복귀 보고와 통합 저장.
- 소윤은 산길에서 반드시 구조하며 이후 지역에도 동행한다. 구조/외면 선택은 피난처의 다른 다친 주민에게 적용하며, 소윤 구조와 별도의 선택·감정·대사로 저장한다. 전투 성향의 현재 판정은 감정 시스템 규칙을 따른다.
- 2~4지역 마을에 현묵·하연·스미스(구했으면 소윤)가 따라오고, 지역마다 선택 의뢰 2개. 처리할 의뢰가 없을 때 E는 LLM 잡담이며 NPC 별 호감도가 저장된다. 호감도는 플레이어의 감정 수치와 별개다.
- 보스를 쓰러뜨릴 때마다 감정 수치 감소(복수에 물듦). 최종보스 처치 시 게임 클리어 화면.
- 야영지 보고 후 남쪽 보스맵의 재의 왕 전투. 이전 삿갓 검객 외형, 여덟 공격 패턴·반피 광폭화, 레벨 4 무공 빌드로 약 10분 전투 목표, 사망 재도전과 처치 후 현묵 최종 보고. 두 후속 의뢰를 포함한 산길 구조·동행을 더한 실제 동선은 총 10개 의뢰다.

![먹색 무공 화면](docs/RpgScreenshots/Illustrated/skills.png)

## 실행 준비

1. Unity Hub에서 **Unity 6000.3.10f1**로 프로젝트를 엽니다.
2. 패키지 복원과 임포트를 기다립니다.
3. `Assets/Scenes/Main/Stage1.unity`(1지역)를 엽니다. 타이틀부터 확인하려면 `Assets/Scenes/Main/Title.unity`를 엽니다.
4. 아래 모델 연결을 확인한 뒤 Play를 실행합니다.

### 모델 파일

시작 시 파일이 없는 대화·임베딩 서비스는 비활성화된다. 의뢰와 고정 대화는 진행할 수 있다. 대장장이 자유 대화는 가까이서 E로 연다.

GGUF는 Git에서 제외됩니다. 저장소만 내려받아서는 LLM 준비가 완료되지 않습니다.

연결 점검은 `Tools > AINPC > 검증 > LLM 연결 사전 검사`로 실행한다. 결과는 `VerificationResults/LlmConnection/report.txt`에 기록하며, 모델 파일 존재와 감정·조작권 규칙 검증을 실제 LLM 응답 검증과 구분한다. 현재 연결 상태는 [개발 현황](docs/PROJECT_STATUS_AND_NEXT_STEPS.md)을 참고한다.

- LLM 서버는 씬이 아니라 `Assets/Resources/LLMServices.prefab`에 있고, 게임 시작 때 한 번 떠서 씬이 바뀌어도 유지됩니다.
- 대화·내면 서버(`InnerVoice_LLM_Server`): `Assets/StreamingAssets/Models/AINPC-Qwen3-4B-emo-intent-v2-Q4_K_M.gguf`(의도 분류 형식, 학습 데이터 `Training/data/train_intent.jsonl`). NPC 대화와 내면 대화가 같은 에이전트를 쓰고, 성격은 요청마다 바꾸는 시스템 프롬프트로 나눕니다.
- 임베딩 서버(`Embedding_Server`): `Assets/StreamingAssets/Models/all-MiniLM-L12-v2.Q4_K_M.gguf`. 기억 저장·검색을 확인했습니다(2026-10-12).
- 응답은 JSON grammar(`LLMServices`의 `useJsonGrammar`)로 형식을 강제합니다.

`Training/`에 학습 코드와 노트북이 있습니다. 학습은 게임 실행과 별도 작업이며 GPU·패키지·모델 이용 조건 확인이 필요합니다.

대화 모델은 `Training/train_local.py`(윈도우 + NVIDIA GPU)로 학습합니다. 이 PC의 이전 모델(darkness, 원본 Llama 3 8B)과 학습 산출물은 프로젝트 밖 `C:/AINPC-ModelArchive/`에 보관합니다. 모델 보관 위치와 정리 상태는 [로컬 용량 관리](docs/LOCAL_STORAGE.md), 모델 비교는 [연구 근거](docs/RESEARCH_EVIDENCE.md) 7·8절을 참고하세요.

목표 PC에서 RAM/VRAM, 첫 응답 및 완료 시간은 아직 측정하지 않았습니다. 기존 문서의 RAM 수치와 경량화 속도 배수는 보장 사양이 아닙니다.

## 조작과 성장

HUD·수련·부활·메뉴·내면·퀘스트·타이틀 UI는 씬의 `UIRoot` 아래에서 Play 전에 편집할 수 있습니다. 새 씬 배치는 `Tools > AINPC > Bake Scene UI`를 사용합니다. [배치와 미리보기 방법](docs/RPG_UI.md).

UI 기본 글꼴은 `NeoDunggeunmoPro-Regular.ttf`입니다. TextMeshPro용 동적 폰트는 `Assets/Resources/Fonts/NeoDunggeunmoPro SDF.asset`에 있으며, 추가 한글은 실행 중 생성됩니다. 기존 Paperlogy 폰트는 특수문자 대체용으로 보존했습니다. `Tools > AINPC > Apply NeoDunggeunmo Font`로 씬의 기존 폰트 연결을 다시 적용할 수 있습니다.

- `WASD`: 이동.
- 좌클릭: 일반 공격. 우클릭 길게 누르기: 충전 대시.
- `C`: 능력치 투자. `K`: 무공 트리.
- `Q / R / F`: 습득한 월영참 / 금강호신 / 운기조식. HUD 슬롯은 키·내력·대기시간을 표시하며 클릭으로 시전하지 않습니다.
- `Z`: 이기어검. 기존 9개 무공 모두 최고 단계 달성 후 무공창의 이기어검 버튼에서 포인트 1로 습득.
- `E`: 스토리 NPC 대화·조사. 사망 중 `R`은 재도전이며 금강호신을 시전하지 않습니다.
- `Escape`: 수련 화면 닫기.
- NPC 근처 이동: 대화 진입. 일부 퀘스트도 근접 트리거 방식입니다.

**수련 화면을 열어도 전투는 계속됩니다.** 이동·공격 입력은 차단되므로 안전한 곳에서 여세요. 내면 대화는 별도로 게임 시간을 정지시킵니다.

새 캐릭터는 능력치 5점·무공 3점, 레벨업마다 능력치 3점·무공 1점을 받습니다. 무공창과 단축바는 픽셀 아이콘을 표시하며, 성공한 액티브 무공 사용에만 캐릭터 모션과 효과를 재생합니다.

## 코드의 역할

게임 코드는 `Assets/Game/Scripts/Runtime`에 역할별로 분리되어 있습니다. `Player/PlayerStats.cs`는 성장 데이터, `Presentation/RpgUI.cs`는 표시와 투자 API 호출, `Progression/RpgSkillCatalog.cs`는 정의, `Progression/RpgSkillController.cs`는 비용·쿨타임·효과를 담당합니다. 편집기 도구와 검증 코드는 `Assets/Game/Scripts/Editor`에 있습니다. 자세한 경계와 주의점은 [프로젝트 구조](docs/PROJECT_STRUCTURE.md)를 참고하세요.

`EmotionSystem`이 여섯 감정과 전환 조건을 관리하고 `ControlManager`가 중계합니다. HUD에는 개입 상태를 표시합니다. 세부 규칙은 [감정 시스템 설계](docs/superpowers/specs/2026-11-14-emotion-hexagon-design.md)를 참고하세요.

`DialogueManager`와 `InnerVoiceManager`가 대화를 처리하고 `LLMResponseParser`가 NPC 대화의 호감도 변화량과 내면 대화의 의도를 읽습니다. 내면의 감정 변화는 게임 규칙으로 계산합니다. 모든 턴과 강탈은 `ResearchLog`가 `research_log_v3.csv`에 남깁니다.

`QuestManager`는 게임 이벤트로 목표 진행도를 갱신합니다. `Resources/Quests`에 첫 섬 정의가 있습니다. LLM의 말이 아니라 게임 로직이 퀘스트 완료·보상을 판정하도록 유지해야 합니다.

## 저장

실제 저장은 `Application.persistentDataPath`를 사용합니다. 현재 Windows 기본 경로는 `%USERPROFILE%/AppData/LocalLow/DefaultCompany/AINPC`입니다.

- `player_save.json`: 플레이어 성장·체크포인트·Mood·퀘스트 상태를 하나의 스냅샷으로 저장합니다. 임시 파일 검증/교체와 이전 백업을 사용합니다.
- 기존 `quest_save.json`: 첫 통합 저장 시 가져오며 원본을 삭제하지 않습니다. 통합 이후에는 별도로 쓰지 않습니다.
- `Memory/`: NPC·내면 기억(RAG zip). `research_log_v3.csv`: 연구 로그. 둘 다 세이브와 같은 폴더를 따릅니다.
- 검증: 실제 저장과 분리한 `VerificationResults` 아래 폴더.
- 에디터에서 직접 시험할 때는 `Tools > AINPC > 테스트 세이브로 플레이`를 켜면 실제 세이브의 사본으로 플레이합니다.

주 파일이 손상되거나 없어도 백업을 확인합니다. 복구 불가능한 저장이나 더 최신 형식은 기본값으로 덮어쓰지 않습니다. 저장 실패 시 현재 진행은 메모리에 남지만 종료하면 마지막 정상 저장으로 돌아갑니다. 테스트 목적으로 실제 저장을 삭제하지 마세요.

## 검증

실행 명령은 [RPG UI 문서](docs/RPG_UI.md)에 있습니다. 검증은 빈 씬을 만들므로 **작업 씬을 저장하고 에디터를 종료하거나 별도 프로젝트 복사본에서 실행**하세요.

- `RpgVerification.Run`: 성장·저장·먹색 테마·실제 버튼 콜백과 Unity 캡처.
- `RpgPlayVerification.Run`: Play 모드 피해·회복·방어·마나·쿨타임·중복 피격·메뉴 입력 차단.
- `RecoverySaveVerification.Run`: 사망/복귀, 저장 중단 주입, 보상 중복 방지, 백업, 분리 저장 마이그레이션, 선택·호감도·감정 수치 보존. 열린 에디터에서 돌려도 됩니다.
- `HubStoryVerification.Run` / `RunLeft`: 마을 의뢰와 피난처 주민의 구조·외면 분기, 기존 슬롯 호환.
- `OpeningStoryVerification.Run`: 실제 동굴 출구 → 산길 소윤 구조·첫 강탈 → 동행 → 하연 인계 → 현묵 대화 → 저장 재로드.
- `ResearchExperiments.RunJsonGrammarComparison` (플레이 모드): JSON grammar 끔/켬 비교. [연구 근거](docs/RESEARCH_EVIDENCE.md).
- 산출물은 `VerificationResults/`에 보존하고 Git에서는 제외합니다. 선별한 화면은 `docs/RpgScreenshots/`에 있습니다.

이 검사는 실제 LLM 품질, 첫 섬 완주, 실사용 마우스 조작, 배포 빌드, 보스 밸런스를 보장하지 않습니다.

## 먼저 해결할 제한

1. 사망 복구 구현 완료: R/재도전 버튼으로 복귀합니다. 씬별 안전 체크포인트 배치와 Main 플레이 검증은 남아 있습니다.
2. (해결 2026-10-13) 내면 대화는 응답이 20초 멈추면 요청을 취소하고 닫습니다. NPC 대화도 시간을 넘기면 요청을 취소합니다.
3. 일부 선택 퀘스트는 구역에 들어가기만 하면 완료됩니다. 선택·보스 처치·조작권 조건으로 교체해야 합니다.
4. 첫 섬 보스가 해금하는 `isle2_arrival` 데이터가 없어 다음 섬으로 이어지지 않습니다.
5. 플레이어·퀘스트·Mood 통합 저장 구현 완료. RAG 기억 기록과 연출은 파일 트랜잭션 밖이며, 과거에 이미 어긋난 분리 저장을 자동 판별하지는 못합니다.
6. 씬의 `UIRoot`에 먹색 팔레트를 적용했습니다. NPC 대화창 등 `UIRoot` 밖의 화면까지 모두 통일한 것은 아닙니다.

사망 복구와 저장 안정성은 후속 작업으로 개선했습니다. 나머지 항목은 미해결이며 [개선 계획](docs/DEVELOPMENT_REVIEW_AND_PLAN.md)에 범위를 구분했습니다.

## 외부 에셋과 크레딧

- 추론 런타임: [LLMUnity / undreamai](https://github.com/undreamai/LLMUnity). 포함 라이선스를 확인하세요.
- 목재/종이 UI: Black Hammer, **Fantasy Wooden GUI : Free 2.1**. 공식 패키지 PNG 6개. [출처 기록](Assets/Resources/RpgWooden/README.md).
- 글꼴: 프로젝트의 Paperlogy TMP 에셋. 배포 전 원본 이용 조건과 고지 파일 점검이 필요합니다.
- 대화 모델: AINPC-Qwen3-4B 는 Qwen/Qwen3-4B-Instruct-2507(Copyright 2024 Alibaba Cloud, Apache License 2.0)을 파인튜닝한 수정본입니다. 수정 사실을 적은 고지 `NOTICE.txt` 와 라이선스 사본 `QWEN3_LICENSE.txt` 는 `Assets/StreamingAssets/Licenses/` 에 있어 빌드에 같이 들어갑니다.

외부 아트는 프로젝트 자체 저작물이 아닙니다. 독립 재배포와 공개 저장소 포함 여부는 배포 전에 확인해야 합니다.

- 사냥터별 지형·공격 패턴: [HUNTING_REGIONS](docs/HUNTING_REGIONS.md)



### 적 반응 개선

일반 적의 발견 지연·방향 고정 공격 예고·피격 경직과 개체별 이동 속도 차이, 주변 적 분리 이동을 적용했다. 지역 적은 기존 공격 예고를 유지하면서 피격 시 예고와 돌진을 취소한다. 자세한 동작과 검증 범위는 [사냥터 밸런스](docs/HUNTING_BALANCE.md)의 적 반응 항목을 따른다.

### 전투 카메라

카메라가 진행 방향을 조금 앞서 추적하고 화면 크기를 고려해 맵 경계를 제한한다. 보스전에는 플레이어·보스·공격 예고를 함께 담는 자동 줌을 적용한다. 흔들림 강도를 조절할 수 있고 예고 중에는 흔들림이 줄어든다. 세부 설정과 검증 범위는 [보스 문서](docs/ASH_KING_BOSS.md)의 카메라 항목을 따른다.

### 외부 스킬 이펙트

Q·R·F에 PVFX Foundry의 검기·금빛 진법·회복 기운 스프라이트 애니메이션을 적용했다. 출처, 재생 방식과 검증 범위는 [RPG UI 문서](docs/RPG_UI.md)의 외부 스킬 이펙트 항목을 따른다.

마을 NPC 외형: VillageCast 스프라이트 20종으로 일반 주민 16명과 주요 인물 4명을 구분하며, 주인공의 실제 그림 높이에 맞춰 크기를 조정한다. 상세 기준은 `docs/NPC_SOCIAL_PERSONA.md`를 참고한다.
