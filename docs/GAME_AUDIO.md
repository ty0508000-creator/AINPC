# 게임 사운드

GameAudio는 실행 시 세션 소유 GameObject를 만들고 씬 전환 동안 유지한다. AudioClip은 Resources/Audio/GameAudioLibrary 에셋에서 참조하며 소스 오브젝트는 종료 시 정리된다.

Unity Asset Store에서 받은 무료 팩 3종을 사용한다.

- Path of Adventure — Kounine. Menu/Village/Field/BossBattle의 Loop 버전을 타이틀·마을·사냥터·보스에 사용한다.
- SwordSoundPack — Edoardo Gigante. 검 휘두르기 변주 3개를 사용한다.
- RPG Essentials Sound Effects - FREE! — leohpaz. 명중·대시·피격·사망·회복·호신·궁극기·내면 개입과 반환·수련 및 일시정지 메뉴·레벨업에 사용한다.

세 패키지는 Unity Asset Store에서 사용자 계정의 My Assets를 통해 다운로드하고 원본 경로와 메타데이터를 보존해 임포트했다. 배포 조건은 각 패키지에 적용되는 Standard Unity Asset Store EULA를 따른다. 기존 공격 및 전환 AudioClip이 지정되어 있으면 해당 클립을 사용한다.

장면 이름의 Boss/Arena, Hunt, Title 문자열에 따라 보스·필드·타이틀 배경음을 선택하며, 나머지는 마을 테마를 사용한다. 전체 음량은 기존 설정의 AudioListener.volume을 따른다. 동일 효과음은 0.07초 간격으로 제한한다.

환경음, 발소리, 개별 BGM·효과음 음량과 크로스페이드 전환은 추가 작업이 필요하다. 검격 변주는 번호로 된 원본 파일 중 세 개를 배정했으며 실제 청취와 플레이 상황에서 음량·반복감 검사가 필요하다.
