# Windows 빌드 안내

## 실행

`Builds/Windows64/Mumi.exe`를 실행합니다. 다른 PC로 전달할 때는 `Windows64` 폴더 전체를 복사합니다. 실행 파일만 복사하면 실행되지 않습니다.

1인 시연은 방을 만든 뒤 다른 참가자가 없는 상태에서 P를 눌러 시작합니다. 남편(상인) 배역으로 고정되며 배역서와 주의사항을 읽은 뒤 프롤로그를 진행합니다. 조사 중 사또·아내·기생에게 E로 질문할 수 있고, 증거를 확보하면 진술이 달라질 수 있습니다. 첫 조사부터 회수 가능하며 양도·공개·중간 투표·2차 조사는 사용하지 않습니다.

조작: WASD 이동, E 조사·대화·문, Tab 견문록, B 배역서, Esc 설정. 단계 진행 버튼에는 확인 창이 표시됩니다.

4인 플레이는 한 사람이 방을 만들고 나머지는 방장의 주소와 같은 포트(기본 7777)로 접속합니다. 같은 PC에서 여러 실행 파일을 테스트할 때는 각 실행에 서로 다른 `-mumiProfile player1` 등의 인수를 지정합니다. 이 옵션은 재접속 식별자를 분리합니다.

## 다시 빌드

Unity 6000.3.10f1과 Windows Build Support가 필요합니다. Play 모드를 종료하고 열린 씬을 저장합니다.

- `Mumi > Build > Validate Windows Build`: 씬과 핵심 에셋 참조 검사
- `Mumi > Build > Build Windows x64`: 검사·설정 후 Windows x64 일반 빌드

결과는 `Builds/Windows64/Mumi.exe`, 검사와 빌드 기록은 `Artifacts/Build`에 생성됩니다. 포함 씬은 MainMenu, Lobby, Village, Resolution입니다. 원본 Demo와 SampleScene은 프로젝트에 보존하고 빌드 목록에서는 제외합니다.

모델·텍스처·음악·대사 등은 씬과 설정 에셋의 직렬화된 참조를 통해 포함됩니다. `Resources.Load`를 사용하지 않으므로 이들을 Resources 폴더로 이동할 필요가 없습니다.

검증 범위와 빌드 결과는 `Artifacts/Build/status.json`, `messages.txt`, `preflight.txt` 및 별도 실행 확인 기록을 참고합니다. 에디터의 4클라이언트 테스트는 실제 여러 PC 사이의 접속 검증을 대신하지 않습니다.
