산골 마을 NPC 모델 — 2026-11-30

새로 생성한 외형 3명: Chief(촌장), ResidentWoman(여성 주민), Woodcutter(나무꾼).
Meshy-t2.5 smart-topology 약 15,000 삼각형, 2K base color/normal/roughness/metallic 원본, Meshy 리깅을 사용했다. Unity URP 재질은 base color와 normal을 사용하며 금속성 0, smoothness .14로 거친 천을 표현한다. 원본 roughness/metallic 파일은 보관했다.

각 인물 하위 폴더:
- VillageNPC_*.prefab: 리깅 모델, 자동 재생 Animator, 몸통 CapsuleCollider를 가진 배치용 프리팹.
- *_Idle.anim: 4초 반복 호흡 모션. 새 골격의 걷기 중립 포즈에서 작성. 루트 이동 없음, 발 고정. 촌장/여성/나무꾼의 상태 재생 속도를 조금 다르게 설정했다.
- *_Idle.controller: 기본 Idle 상태 하나. 별도 스크립트 없이 Play하면 재생한다.
- *.mat: URP Lit 재질.

리그는 Generic이다. Humanoid 자동 리타기팅이나 입 모양/표정 애니메이션을 구현한 것은 아니다. 기본 walking/running FBX는 원본 폴더에 보관했지만 프리팹은 대기 전용이다. 여성 모델의 머리 주변 긴 슬리버 삼각형은 ResidentWoman_Cleaned.asset에서 정리했으며 Rig.fbx 원본은 유지했다.

원본 위치: Assets/MeshyImports/VillageNpcs/{Chief,ResidentWoman,Woodcutter}.
Source.fbx 및 Source_textures는 텍스처 생성 결과, Rig.fbx는 리깅 결과, Walking.fbx와 Running.fbx는 리깅에 포함된 기본 동작이다. 원본 및 로컬 생성 프리팹의 참조를 유지해야 한다. 외부/원본 미디어는 기존 Git 제외 정책을 따른다.

검수 씬: NpcAppearanceReview.unity. 왼쪽부터 나무꾼 / 여성 주민 / 촌장. Play하면 기본 Idle을 볼 수 있다. 이 씬은 게임 빌드 흐름에 등록하지 않았다.
Mumi > Village NPCs 메뉴에서 재생성 또는 Verify and Capture 가능. 재생성은 해당 생성 산출물을 덮어쓰므로 수동 수정본은 다른 프리팹/에셋으로 복사해서 작업한다.

확인 결과: 51개 검사 통과. 스킨 및 뼈 참조, 텍스처, 약 15K 폴리곤, 모든 애니메이션 경로, 4초 루프의 회전/위치 이음새, 호흡 변화, Animator 실제 진행, 8개 샘플의 유효 메시 범위와 지면 접지를 확인했다.
검수 보고서: Artifacts/NpcGeneration/verification.txt
외형 캡처: Artifacts/NpcGeneration/npc-lineup.png 및 인물별 idle-front/angle/breath.png.
생성 task/비용: Docs/Story/npc-generation-tasks.json. 승인 예산 60크레딧 전부 사용, 추가 idle 비용 0.

외형 생성 작업에서는 맵에 연결하지 않았으나, 이후 사용자 요청으로 Valley Village/Village Investigation에 세 NPC를 배치하고 씬 인스턴스에 NpcDialogueActor와 대화 데이터를 연결했다. 이 폴더의 원본 프리팹과 검수 씬은 외형/Idle 전용으로 유지한다. 플레이어 모델과 네 배역서는 교체하지 않았다. 실제 증언과 조건은 Docs/Story/village-investigation-implementation-v1.txt를 참고한다.
