# SampleScene 전용 네트워크 플레이

이 폴더는 시제품 전용입니다. 네임스페이스는 Mumi.SampleMultiplayer이며,
기존 Assets/Scripts/FirstPersonController.cs와 원본 캐릭터 에셋은 수정하지 않습니다.

## 구성
- Scripts/SampleNetworkSession.cs: IP/포트 접속 UI, 호스트 시작, 종료, 스폰 위치 배정.
- Scripts/SampleNetworkPlayer.cs: 소유자 입력/카메라/몸체 표시, 이동, 점프, 달리기,
  애니메이션 Speed와 카메라 pitch 공유, R키 네트워크 텔레포트.
- Scripts/SampleOwnerNetworkTransform.cs: 소유자 권한 위치/회전 동기화.
- Prefabs/SampleNetworkPlayer.prefab: SampleScene 전용 플레이어.
- Prefabs/SampleNetworkPrefabs.asset: SampleScene 전용 네트워크 프리팹 목록.
- Assets/Scenes/SampleScene.unity: Sample Multiplayer와 대기 화면용 카메라 배치.

전역 자동 초기화를 사용하지 않습니다. SampleScene이 언로드되면 네트워크를 종료하고
DontDestroyOnLoad로 이동한 NetworkManager도 제거합니다.

## 실행
1. SampleScene을 Play하고 **방 만들기**를 누릅니다. 호스트도 캐릭터 선택 화면으로 진입합니다.
2. 별도 실행 파일에서도 SampleScene을 실행합니다.
3. 같은 PC라면 IP 127.0.0.1, 다른 LAN PC라면 호스트 PC의 LAN IP를 입력합니다.
4. 양쪽 포트를 동일하게 설정(기본 7777)하고 **방 참가하기**를 누릅니다.
5. 양반 또는 남성 B 카드를 누르고 **선택 확정**을 누릅니다. 확정된 인물로 스폰됩니다. 여성 A와 기생은 준비 중입니다.
6. WASD 이동, Shift 달리기, Space 점프, R 스폰 위치 복귀, Esc 메뉴/커서 전환.
7. **방 나가기**로 연결을 종료하고 다시 호스트/접속할 수 있습니다. 현재 정원은 2명입니다.

## 캐릭터 선택

- `SampleNetworkSession.Selection.cs`: 서버가 관리하는 선택 요청, 전체 점유 상태 동기화, 선택 후 플레이어 생성.
- `CharacterSelectionRoster.cs`: 양반(0), 남성 B(1)의 서버 점유 관리. 같은 인물의 중복 선택 및 한 사람의 재선택을 거부합니다.
- `CharacterSelectionUI.cs`: 두 선택 가능 카드와 두 준비 중 카드, 서버 확인 전 비활성화, 확정 및 나가기 버튼.
- `Prefabs/StoryCharacters/Magistrate_Player.prefab`, `MaleB_Player.prefab`: 공통 조작/견문록을 유지하는 두 플레이어.
- 방 입장 시 자동 플레이어 생성은 꺼져 있습니다. 서버는 요청 발신자를 Netcode에서 확인하고, 자리를 먼저 점유한 후 해당 프리팹을 그 사람의 소유로 스폰합니다. 스폰 실패 시 점유를 반환합니다.
- 선택은 확정 후 변경할 수 없습니다. 연결 종료 시 캐릭터와 참가 자리를 반환하며, 새 방에서는 전부 초기화됩니다. 재접속 시 자동 복구는 없습니다.
- 서버의 버전 번호가 있는 점유 스냅샷을 늦게 들어온 참가자에게도 전달합니다. 이전 스냅샷 및 클라이언트가 위조한 상태는 무시합니다.
- `Mumi > Setup Character Selection`: 두 플레이어와 미리보기 이미지, 프리팹 등록 및 씬 참조를 갱신합니다.

### 캐릭터 선택 검증

동일 Unity 프로세스에서 독립 NetworkManager와 UnityTransport를 사용하는 실제 로컬 호스트/클라이언트 연결로 확인했습니다.

- 선택 전 플레이어가 생성되지 않음; 실제 카드/확정 버튼 이벤트로 선택한 모델 스폰.
- 두 참가자가 같은 캐릭터를 요청했을 때 하나만 성공하며, 패한 참가자는 다른 인물을 선택 가능.
- 선택한 양반/남성 B 플레이어가 두 피어에 올바르게 복제됨.
- 준비 중 인물, 잘못된 ID, 이미 점유한 인물, 반복 선택 요청 차단.
- 클라이언트가 위조한 점유 상태 및 오래된 서버 스냅샷 무시.
- 세 번째 참가자 거절; 퇴장 시 자리 반환; 늦은 참가자의 최신 상태 수신 및 반환된 인물 재선택.
- 방 재생성 시 선택 초기화; 선택 화면을 닫은 뒤에도 견문록 EventSystem 유지.
- 선택 화면 캡처: `Artifacts/CharacterSelection.png`. 별도 실행 파일/별도 PC의 LAN 검증은 아직 수행하지 않았습니다.

실행 파일의 선택적 인수: -sampleHost 또는 -sampleClient (기본 127.0.0.1:7777).
두 실행 환경 모두 동일한 씬과 프리팹을 포함해야 합니다.

## 범위
직접 IP 접속을 사용하는 호스트/클라이언트 시제품입니다.
Relay, 인증, 참가 코드, 로비, 호스트 이전, 경쟁 게임용 서버 이동 검증은 포함하지 않습니다.
공유 배경은 정적이며 다른 플레이어의 CharacterController는 비활성화합니다.
몸의 회전과 이동 애니메이션을 공유하며 상하 시선은 카메라 회전 값만 공유합니다.
다른 플레이어 모델의 머리/상체 조준 포즈는 별도 작업입니다.

## 확인 기록
- Unity 스크립트 컴파일 통과.
- 에디터 호스트 시작, 플레이어 스폰, 소유권, CharacterController/카메라 활성화 확인.
- 별도 실행 파일 빌드는 기존 URP Compatibility Mode 설정으로 중단됨.
  따라서 두 프로세스 간 접속/동기화와 LAN 접속은 아직 검증하지 못했습니다.
  빌드 오류 메시지는 URP_COMPATIBILITY_MODE를 Player Scripting Define Symbols에
  추가하도록 안내합니다. 프로젝트 전체 렌더링 설정은 이 작업에서 변경하지 않았습니다.
