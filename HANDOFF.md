# Ultimate Editor 개발 인수인계

2026년 11월 30일에 커밋 `40ee596f39075dcc0eed6c2b9f7f02a8e80e5490`을 기준으로 작성했다. 12월 14일에 빈 슬롯 판정 수정 및 39개 버전 일괄 검사 결과를 추가했다.

현재 제품은 Python 프로그램이 아니라 **PKHeX 플러그인과 별도 C# 생성 검색기**다. 본가 39개 버전의 후보 목록을 지원하지만, 모든 버전의 모든 경로와 조건 조합이 실세이브로 검증된 상태는 아니다. 다음 작업은 기능을 다시 만드는 것보다 실제 최신 세이브 검증, 남은 생성기 한계와 오류 진단, 문서 정합성 개선부터 시작하는 것이 좋다.

## 사용자의 최종 요구사항

- 지방 도감이 아니라 **해당 게임 전체**의 직접 입수 후보를 다룬다. HG처럼 세대와 지방이 다른 리메이크도 게임 기준이다.
- 일반 교배는 전부 제외한다. 게임 내 선물 알은 포함하며 자동 부화나 진화 확장은 하지 않는다.
- 일반 야생은 종·폼별 최저 레벨 경로를 하나 선택한다. 야생 미진화체가 있으면 일반 야생 진화형은 제외한다.
- **고정 심볼 포획은 위 일반 야생 축약 규칙에서 제외하고 별도 보존**한다. 전설 여부와 무관하게 야생 포획에 표시한다.
- 게임 내 선물, NPC 교환, 이벤트 포획, 직접 배포 카드를 포함한다. 직접 배포는 기존 목록과 같은 종이어도 카드별 중복을 허용한다.
- 기본적으로 외부 교환·다른 세대 전송을 목록 근거로 삼지 않는다. 다만 사용자가 별도로 요청한 거울 버전과 GC·AR 연동은 명시적 예외다.
- 거울 버전은 같은 작품군의 나머지 버전을 모두 포함한다. RSE와 DPPt는 각각 나머지 두 버전까지 포함한다. 일반 종은 기본 버전 우선이며 상대 버전 전용 후보를 구분한다.
- **입수 선행 조건은 모두 이미 충족한 것으로 가정한다.** 확인 체크박스와 그로 인한 차단을 다시 넣지 말 것. 스토리 플래그 자체를 수정하는 기능은 아니다.
- 미지정 NPC 교환 레벨은 기본 50으로 처리한다. 고정 수령 레벨이 있으면 고정값을 유지하고 허용 레벨 범위를 따른다.
- 성별·이로치·성격·특성·IV를 미리보기에서 지정한다. IV 입력 UI는 `무관 / Z(0) / V(31)`만 제공한다. 백엔드의 0~31 지원은 유지한다.
- 개체당 검색 기본 시간은 30초이며 1~120초로 설정할 수 있다. 조건을 임의로 완화하거나 이로치를 위해 원래 SID를 바꾸지 않는다.
- 목록 화면에서 공통 만난 날짜를 정하면 최초 생성과 재검색 전체에 적용한다.
- 여러 개체 검색에서 실패한 개체와 이유를 보여 주고 성공한 개체만 반영할 수 있어야 한다. 실패한 행의 조건을 고쳐 재검색할 수 있다.
- 기존 포켓몬·알·잠긴 슬롯·보호 슬롯을 덮어쓰지 않는다. 최종 파일 저장은 PKHeX에서 사용자가 수행한다.

## 작업 위치와 실행 환경

| 항목 | 위치 또는 버전 |
| --- | --- |
| 공유 작업 폴더 | `C:\Users\godwn\Pokemon Edit Project` |
| Git 저장소 | 위 폴더의 `ultimate_editor` 하위 디렉토리 |
| PKHeX 호스트 | 작업 폴더의 `PKHeX.exe` |
| 설치된 플러그인 | 작업 폴더의 `plugins/UltimateEditor.dll` |
| 기준 PKHeX.Core | 26.12.02 호스트에 포함된 어셈블리 26.12.2.0. `plugin/Directory.Build.targets`에서 세 프로젝트의 참조와 SHA256을 관리한다. |
| 기준 PokeFinder 소스 | `vendor/pokefinder/PokeFinder-3624cb7737da247f22d3afa5265a0698f8be8fc1` |
| 로컬 SDK | `tools/dotnet/dotnet.exe`, .NET 10 |
| 플러그인 프로젝트 | `plugin/UltimateEditor`, `net10.0-windows`, WinForms |
| 검색기 프로젝트 | `plugin/GeneratorWorker`, `net10.0` |
| 콘솔 검사 프로젝트 | `plugin/SmokeTests`, `net10.0` |
| 배포용 DLL | `dist/UltimateEditor.dll` |
| 배포 대기 검색기 | `dist/generator-package` |
| 실행 중 사용하는 검색기 | `dist/UltimateEditor.Generator` |
| 빌드와 검사 로그 | `output` |
| 이전 DLL 백업 | `backups` |

`tools`·`vendor`·`output`·`bin`·`obj`·세이브 파일은 `.gitignore` 대상이다. **Git 저장소만 복제하면 SDK·의존 소스·검사 세이브·과거 로그가 같이 오지 않는다.** 다른 컴퓨터로 넘길 때 별도 확보해야 한다. `poke_prepare.py`, `tests`, `data`, `DATA_RESEARCH.md`, `INJECTION_RESEARCH.md`는 초기 Python/PokeAPI 준비·연구 자료이며 현재 플러그인 실행 경로와 구분해야 한다. 현재 후보 목록의 주 데이터 원천은 PKHeX의 인카운터 DB이며 PokeAPI를 런타임 주입 엔진으로 쓰지 않는다.

확인 당시 설치 DLL과 배포 DLL은 같고, 실행 검색기와 배포 대기 검색기도 같았다. SHA256은 다음과 같다.

```text
UltimateEditor.dll
E2FA1BFECC51E30701983FFCA53C4924D8963C2B436AED48A33C361C236F8B9B

UltimateEditor.Generator.dll
B1F54369EF1C9F003F73AD9116C604C88CBD4FD8187D2743C78FC84798E92DC5

PKHeX.Core.dll
830DFC30FBC6724F657B0703066EC04680EDB5E992A3F88896FD6BD8D1BE01F9
```

## 구성과 소스 진입점

실행 흐름은 `세이브 버전 결정 → 후보와 거울·연동 결합 → 목록 필터·조건 설정 → 복제본 생성·검사 → 미리보기·재검색 → Commit → PKHeX에서 파일 저장`이다.

| 파일 | 역할 |
| --- | --- |
| `plugin/UltimateEditor/Plugin.cs` | 도구 메뉴, 목록 창, 경로 필터, 공통 날짜, 트레이너 입력, 미리보기와 반영 연결 |
| `GameProfile.cs` | 39개 정확한 버전, 작품군과 거울 버전, 모호한 세이브 버전 처리 |
| `EncounterAdapter.cs` | 인카운터 타입을 야생·선물·교환 등으로 분류, 심볼 여부 판정 |
| `EncounterCatalog.cs` | PKHeX 후보 열거, 경로 ID와 원본 템플릿 매핑, 캐시 |
| `SelectionPolicy.cs` | `Route` 모델, 일반 야생 축약, 진화형 제외, 심볼 예외 |
| `MirrorCatalog.cs` | 거울 병합, 기본 버전 종 우선, 상대 트레이너 프로필 |
| `LinkedCatalog.cs` | GC·AR 서처 후보와 원본 템플릿 매핑 |
| `DistributionCatalog.cs` / `DistributionSources.cs` | 직접 배포 목록·수령 언어, 원본 6·7세대 카드 로딩 |
| `DistributionDates.cs` | 카드 기록일·공식 수령 가능 기간 구분, 수동 날짜 적용·검증 |
| `AcquisitionRequirements.cs` | NPC 최소 레벨 근거, 참고용 입수 조건, 실제 출신 언어 제한 |
| `LocationNames.cs` | 장소 ID의 지역 이름 표시 |
| `TrainerIdCodec.cs` / `TrainerLanguage.cs` / `MirrorTrainerPanel.cs` | 표시 ID 변환, 세이브 언어와 거울·연동 트레이너 입력 |
| `GenerationSettings.cs` / `GenerationDialog.cs` | 요청 조건 모델과 UI, 엄격한 결과 일치 검사 |
| `GenerationEngine.cs` | 검색기 안의 경로별 생성·PID 계산·검증 |
| `Static9SeedSearch.cs` | 스칼렛·바이올렛 간식 전설 25종의 지정 V 위치로 64비트 시드를 구하고 PKHeX로 재생 검증 |
| `PokeFinderRng.cs` | PokeFinder IV→PID 포트와 PKHeX의 빠른 시드 역산 연결 |
| `GenerationWorkerClient.cs` | 별도 프로세스 실행, JSON 왕복, 시간 제한과 취소 |
| `BoxSlotScanner.cs` | 버전별 빈 슬롯 인식, 시작 박스부터 순환, 보호 슬롯 제외 |
| `InjectionPlan.cs` | 사본 준비·재판독·기존 개체 보존, 부분 실패, Commit·Undo |
| `PreviewSearchSession.cs` / `PreviewSearchDialog.cs` | 조건 변경 시 이전 결과 반영 차단, 성공·실패 행과 재검색 |
| `ScarletVioletCatalog.cs` | SV·Z-A의 별도 후보 로딩 경로 |

표에서 첫 행 이후 파일명은 `plugin/UltimateEditor` 기준이다. Worker와 SmokeTests는 여러 비 UI C# 파일을 링크해 컴파일하므로 공통 파일 추가 시 각 `.csproj`의 `Compile Include`도 확인한다.

### 계산 방식

- **3·4세대 일부 경로:** PokeFinder의 Method 1/Reverse/2/4, XD/Colo, Cute Charm 계산을 포팅했다. 시드 복구는 현재 PKHeX의 격자 역산을 사용한다. `SuggestedSID`는 진단 데이터일 뿐 실제 SID로 대입하지 않는다.
- **3세대 일반 야생:** 실제 성격 일치 PID에서 추첨을 끝내도록 별도 Method H 검색을 구현했다. 이로치 검색은 고정 TID/SID의 524,288개 이로치 PID 후보에서 H1/H2/H4를 검증한다. 안농은 이 전용 분기에서 제외된다.
- **5세대 일반 야생·일반 고정 선물의 무작위 이로치:** `GenerateShiny5`가 `MonochromeRNG.GetShinyPID`로 PID를 만들고 성별·특성·야생 XOR 규칙을 검증한다. 성격과 IV는 이 세대에서 독립적이다. 고정 이로치와 잠금 경로는 별도 원래 제약을 따른다.
- **5세대 무작위 PID 배포:** PGF의 `PID == 0 && PIDType == 1`에 대해 원래 배포 생성기를 Worker 제한 시간 안에서 반복한다. 고정 PID의 이로치 충돌은 명시적으로 거절한다.
- **나머지 세대·특수 경로:** PKHeX의 원래 경로별 생성기를 사용한다. PokeFinder GUI를 실행하거나 최신 게임에 PokeFinder 지원이 있다고 가정하지 않는다.
- 생성 결과는 요청 조건과 대조하고 `LegalityAnalysis.Valid`, `Info.FrameMatches`, `Info.PIDIVMatches`를 확인한다. 적법성 통과를 실제 부팅 시드·소비 프레임·스토리 진행 이력의 증명으로 해석하면 안 된다.

### 사본 반영과 실패 처리

`InjectionPlan.Prepare`는 원본과 작업 사본을 분리한다. 성공 개체만 빈 슬롯을 소비하며 개별 슬롯 쓰기도 별도 사본에서 검증한 뒤 채택한다. UI는 `continueOnFailure: true`를 사용한다. 성공 결과와 `GenerationFailure`를 함께 미리보기에 전달하며, 모두 실패한 경우 결과 반영을 막는다.

개별 검색 실패와 달리 사용자 취소, 전체 저장 공간 부족, 사본 재판독·체크섬·기존 슬롯 보존 실패는 전체 작업을 중단한다. 특히 현재는 생성 전 **선택 수 전체만큼** 빈 슬롯이 있는지 검사한다. 일부 생성이 나중에 실패할 것을 예상해 용량 조건을 완화하는 동작은 구현하지 않았다.

미리보기에서 조건을 바꾸면 이전 결과는 반영할 수 없다. 재검색 결과는 성공·실패 경로를 합쳐 원래 경로 집합과 일치해야 한다. Commit 직전 원본 fingerprint를 확인하고 변경된 세이브에 오래된 미리보기를 적용하지 않는다. Undo는 같은 창의 마지막 반영 한 번이며, 이후 다른 편집이 있으면 거절한다.

## 완료한 기능과 수정 이력

| 항목 | 현재 상태와 중요한 세부 사항 |
| --- | --- |
| 게임 자동 인식 | 게임 전체 후보를 조회한다. 원시 FR/LG·R/S처럼 모호한 버전은 사용자가 정확한 기본 버전을 선택한다. |
| 거울 버전 | 작품군의 다른 버전 전체를 병합하며 상대 버전 전용 행을 색상으로 구분한다. 6·7세대는 원본 국가·지역 정보도 필요하다. |
| ID와 언어 | 최근 세대의 표시 ID 변환과 원시 TID/SID를 구분한다. 구작 언어 값 0 등의 가져오기 문제를 보완했다. |
| NPC 교환 | 50레벨 기본 처리와 고정 레벨 유지. HG/SS는 원래 생성기가 Ball을 Version보다 먼저 넣어 확장 볼 바이트가 빠지던 문제를 보정했다. |
| 외부 연동 | GBA 대상 콜로세움/XD의 정화 완료 PK3 변환과 원본 트레이너, BW2 전용 AR 서처 26종·폼을 지원한다. AR 레벨은 배지 수에 따른 5~40이다. |
| 연동 필터 | 연동 게임을 선택하면 연동 포함도 자동으로 켠다. AR 서처의 한국어·영어 검색어를 지원한다. |
| 선행 조건 | 사용자 요청으로 모두 충족 가정. `NeedsReview`는 false이며 구 `prerequisitesReviewed` 인자는 호환용으로 남아 있다. |
| 직접 배포 | 카드별 중복, 기본 수령 언어·공통 언어 필터, 검토용 전체 언어 표시를 제공한다. 언어와 실제 배포 국가를 동일시하지 않는다. |
| 날짜 | WC6Full/WC7Full 로더가 없는 날짜에 오늘을 써 넣는 문제를 원본 리소스 재로딩으로 회피한다. 알려진 수령 기간 또는 진짜 카드 기록일을 사용한다. 날짜 없는 6·7세대 카드는 직접 입력 전 반영을 막는다. |
| 공통 날짜 | 목록 상단에서 설정하며 이후 생성·재검색에 적용한다. 켜져 있는 동안 미리보기 개별 날짜는 잠긴다. 3세대는 날짜 필드가 없어 비활성화한다. |
| 개체 조건 UI | 성별·성격·이로치·특성번호와 IV 3개 선택지를 지원한다. 미리보기에서 일괄 설정과 개별 재검색이 가능하다. |
| 부분 실패 | 실패 개체·경로·이유를 표시하고 성공 개체만 반영한다. 실패 행도 수정·재검색할 수 있다. |
| 원본 시드 X | Gen3의 프레임 실패가 Fishy 경고라 `Valid`만으로 통과하던 문제를 수정했다. 호스트 설정의 심각도를 낮추지 않고 별도 프레임 검사로 거른다. |
| SV 치고마 | 레벨 30 고정 포획의 보장 V는 0개다. 3개 이상 V를 지정하면 6회 연속 IV 추첨의 하위 5비트가 31인 위치를 이진 선형 방정식으로 풀고, PKHeX의 `GenerateData` 및 `IsMatch`로 시드와 조건을 검사한다. 검색기 응답과 미리보기의 시드 자료형을 `ulong?`으로 확장했다. |
| SV 고정 성격·IV | 테라파고스와 복숭악동의 무조건 생성 실패는 재현되지 않았으며 사용자 재시도도 성공했다. 성격 충돌 시 기존 오류가 재현됐다. `Static9Constraints`가 고정값과 요청을 비교한 뒤 게임이 덮어쓰는 항목만 난수 검색에서 빼고 최종 개체를 원래 요청과 대조한다. 미리보기 취소 또는 실패 시 해당 행의 검색값은 목록에 자동 저장되지 않는다. |
| 3세대 검색 속도 | 무작위 이로치+IV 맞추기 대신 PID 후보 역산을 도입하고 IV 역산의 65,536회 저비트 순회를 격자 역산으로 교체했다. |
| 5세대 이로치 | 일반 Always 요청을 무시하던 pinned 생성기와 난수 순회 문제를 피하는 전용 생성 경로를 추가했다. BW/BW2 야생·선물·복합 조건 검사 통과. |
| 1·2세대 | PK1·PK2의 목록 크기가 개체 본문보다 커서 빈칸과 기존 개체 비교에서 범위 오류가 났다. 본문과 이름을 분리해 대조한다. |
| 5~7세대 | PK5 성별 기본값, 3DS 언어·지역별 초기화, 레츠고에서 빈 개체 삭제 시 설정되는 능력치를 반영했다. |
| 소드·실드 및 BDSP | PK8의 언어별 기본 이름과 레벨 1 능력치, PB8의 본문만 암호화한 빈칸과 표준 삭제 형태를 구별한다. |
| 레전즈 아르세우스 방목장 | PA8은 방목장에 360바이트 본문만 저장한다. 376바이트 파티 크기로 읽으면 인접 칸과 겹친다. `BoxSlotScanner.Encode`에서 `WriteEncryptedDataStored`를 사용한다. |
| SV·Z-A 초기화 | 레벨 1 능력치가 들어간 빈칸을 인식한다. SV는 두 테라스탈 타입 값이 모두 19인 경우를 포함한다. 종 번호만 보고 판정하지 않고 전체 본문과 체크섬을 대조한다. |
| Z-A 빈 칸 | 포켓몬 본문 뒤 0x40 관리 영역을 빈 칸 판별에서 제외한다. DLC는 빈 칸에도 present=1을 쓴다. 관리 정보와 잠금·보호는 보존한다. |
| 고정 심볼 | BW 고대의 성 불카모스 70, BW2 불카모스 35/65, 자연보호구역 고정 이로치 액스라이즈 60 등을 야생 목록에 보존한다. 입수형태 열과 심볼 검색을 추가했다. |

최근 커밋은 `40ee596 심볼 인카운터 추가`, `79e19f8 5세대 이로치 생성 오류 수정`, `147bcba 경로별 검색 / 선행 조건 확인 삭제 / 만난 날짜 글로벌 조정 / 실패 사례 제외 정상 생성`, `44e710a 날짜 지정 / 원본 시드 X 수정`이다. 상세 원인과 재현 조건은 아래 테스트 파일과 로그로 추적할 수 있다.

## 남은 오류와 검증 공백

### 확인된 문서 오류

README 일부 앞부분에는 아직 다음과 같은 예전 설명이 남아 있다. 현재 동작은 본 문서와 소스를 우선한다.

- 한 개체가 실패하면 전체 배치를 취소한다는 설명: UI의 생성 실패는 지금 부분 성공이다.
- 미판정 NPC 교환 레벨을 반드시 직접 입력해야 한다는 설명: 현재 기본 50이다.
- 모든 야생 진화형을 제외하고 야생을 최저 레벨 하나로 합친다는 설명: 현재 고정 심볼은 예외다.
- 취소가 기본 생성 호출 종료 후에만 적용된다는 설명: Worker 검색은 프로세스 종료로 취소하지만, Worker 밖의 직접 native 변환에는 여전히 지연 가능성이 있다.
- `THIRD_PARTY_NOTICES.md`의 IV 역산을 저비트 전수 순회로 설명한 문구: 현재 `PokeFinderRng.Recover`는 PKHeX 격자 역산이다. 출처·라이선스 표기는 유지하며 계산 방식 설명을 갱신할 필요가 있다.

### 사용자 확인과 테스트 범위

고정 심볼 추가와 Z-A 관리 영역 수정은 자동 검사를 통과했지만, 해당 마지막 수정 후 사용자의 실제 Z-A 세이브에서 정상화됐다는 회신은 없다. 완료된 검사와 사용자 확인을 같은 의미로 보고하지 말 것. 현재 대화에 마지막 수정 후 다시 실패했다는 새로운 미해결 보고도 없다.

소드·실드는 첫 수정에서 PKHeX 표준 빈 PK8의 체크섬 차이를 처리했다. 합성 세이브 검사는 통과했으나 실제 한국어 실드에서 959칸을 모두 놓쳤다. 두 번째 수정으로 언어별 초기화 형식을 추가했다. 실제 실드 세이브로 설치본의 빈칸 959개 인식을 확인하고, 메모리 복제본에서 미리보기·반영·직렬화·자동 재판독·나머지 슬롯 전체 바이트 보존·되돌리기와 원본 파일 불변을 검증했다. 소드는 합성 세이브에서 검사했다.

실제 한국어 `main_PLA`에서 언어별 초기화 925칸과 PKHeX 표준 빈칸 21칸을 모두 인식했다. 설치본에서 기존 포켓몬 14마리의 칸을 제외하는지 확인했다. 메모리 사본에 선물 브케인과 야생 비버니를 함께 넣고 자동 재판독·적법성·나머지 칸 보존·Undo·원본 파일 불변 검사를 통과했다.

12월 14일에 지원 39개 버전의 합성 세이브와 서로 다른 실제 파일 25개를 대상으로 `./check-slots.ps1`을 실행했다. 프로젝트 폴더와 sav 하위 폴더에서 중복을 제외한 파일 24개에 PKHeX가 최근 연 스칼렛 파일 한 개를 `-AdditionalSave`로 추가했다. 동일한 빈칸 목록이 반복 조회와 박스 순환, 점유·삭제 후에도 유지되는지 검증했다. 실제 파일 전체에서 확인된 빈칸과 사용 가능 칸이 일치했다. 게임별 모든 언어·진행 상태를 보장하지 않는다.

스칼렛에서 기존에는 957칸 중 2칸과 954칸 중 1칸만 인식했다. Z-A는 943칸 중 10칸만 인식했다. 수정 후 세 파일의 메모리 복제본에서 3마리 반영, 직렬화와 자동 재판독, 추가 1마리 반영 및 되돌리기를 검사했다. 별도 바이올렛 실세이브가 없어 바이올렛은 합성 검사로 한정했다.

11월 30일 현재 작업 폴더에 `main_SC`, `main_ZA`, `main_AS`, `main_M`, `main_UM`, `main_US`, `main_X`, `Pokemon HeartGold_edit.sav`, `Pokemon White 2_edit.sav`, `Pokemon White_edit.sav` 같은 추가 파일이 있다. 과거 로그의 실세이브 검사 범위와 혼동하지 말 것. 파일명으로 게임을 확정하지 말고 파서로 식별한 뒤 **복사본**을 검사에 사용한다.

### 구현상 한계와 잠재 오류

| 구분 | 현재 한계와 후속 확인 |
| --- | --- |
| 생성 실패 진단 | 전용 분기가 아닌 원래 생성기는 보통 32회만 시도한다. 조건 미반영, 실제 고정값 충돌, 적법성 탈락을 마지막의 같은 일반 오류로 표시할 수 있다. timeout도 수학적 불가능 증명이 아니다. |
| pinned Gen5 RNG | `MonochromeRNG.IsShinyStateOK`에 일반 Always 분기가 없고, 로컬 `LCRNG64.Next32`는 갱신 seed에 상위 32비트만 남기는 코드다. 새 전용 분기가 피하는 범위 밖의 5세대 생성도 감사해야 한다. 최신 upstream 상태에 대한 주장과는 구분한다. |
| 전체 RNG 지원 | 3세대 이로치 역산은 H1/H2/H4와 현재 프레임 판정 범위다. Channel은 포트하지 않았다. 전용 분기 외 최신 게임·레이드 등의 모든 조건 조합을 역산하는 범용 해결기는 없다. |
| 순차 검색과 취소 | 개체별 Worker는 시간 제한·취소가 있지만 배치는 순차 실행이다. Worker 밖의 unrestricted 변환도 있어 모든 native 호출이 동일하게 중단 가능한 것은 아니다. |
| 배포 날짜와 국가 | 모든 카드의 공식 행사 기간·국가 자료를 포함하지 않는다. 카드 기록일은 전체 배포 기간과 다르다. 날짜 없는 카드를 출시일·TID 등으로 임의 보충하지 말 것. |
| 폼과 입수 의존성 | 동적 폼은 주입 제외이며 진화 선행 판정은 종 중심이다. 모든 폼별·분기 진화·특수 조건 의존성을 모델링하지 않았다. |
| 선택형 입수 | 스타터·화석·격투 선물·선택에 따른 배회 전설 등의 상호 배타성을 세이브 플래그와 맞추는 전역 해결기는 없다. 현재는 사용자 요청대로 선행 조건을 충족 가정한다. |
| 심볼 판정 | 현재 Classify가 Wild이고 타입명이 EncounterStatic으로 시작하는지를 사용한다. 새 upstream 타입, 고정 볼이지만 선물이 아닌 경로 등은 분류 감사가 필요하다. 일반 Slot과 심볼을 모두 보존해 동일 종 경로가 여러 개 보일 수 있다. |
| 후보 중복 | 일반 경로는 같은 종·폼 하나만 주입할 수 있다. 여러 심볼 경로가 보여도 동시에 체크하면 거절한다. 직접 배포·연동은 예외다. |
| 슬롯 보호 범위 | 기존 슬롯 최종 비교는 저장 본문과 이름 trash를 기준으로 한다. SV·Z-A 테스트는 원시 전체 슬롯과 Z-A 목적지 footer 보존도 검사하지만, 제품 공통 최종 가드에 party tail·관리 영역 전체 비교가 일반화된 것은 아니다. 새 덮어쓰기 사고가 확인됐다는 뜻은 아니다. |
| 외부 데이터 제한 | GC 원본 트레이너, 거울 버전 원시 ID·언어·지역 등 실제 생성에 필요한 데이터는 여전히 필수다. 선행 조건 충족 가정과 입력 데이터 생략은 다르다. |
| 호환성 | PKHeX 26.12.02에 맞췄다. 일부 데이터는 비공개 필드와 내장 리소스에 의존하므로 PKHeX 업데이트 후에는 연동 경로와 배포 카드 검사도 필요하다. |

## 빌드와 설치

PowerShell에서 반드시 `ultimate_editor`를 작업 디렉토리로 사용한다. 전체 빌드 스크립트는 로컬 SDK·NuGet 경로를 설정하고 Worker→플러그인→SmokeTests를 빌드한 뒤 검사하고 배포 대기 폴더를 만든다.

```powershell
Set-Location 'C:\Users\godwn\Pokemon Edit Project\ultimate_editor'
./build-plugin.ps1
# PKHeX를 완전히 종료한 뒤 실행
./install-plugin.ps1
```

스크립트는 부모 폴더의 `.sav`들을 검사하고 일부 검사는 `Pokemon FireRed.sav`, `Pokemon Platinum.sav`, `Pokemon White.sav`, `Pokemon White 2.sav` 이름을 직접 사용한다. 다른 컴퓨터에서는 해당 테스트 fixture를 먼저 준비해야 한다. `main_*`는 전체 스크립트의 `.sav` 열거에 자동 포함되지 않는다.

26.12.02에서 `EntityImportSettings`의 이전 생성자가 없어져 미리보기를 실행하는 순간 `MissingMethodException`이 발생했다. 지금은 사전 적법성 검사 전에 한 번만 세이브에 맞춘 뒤 `All.Without(EntityImportFlags.Adapt)`로 기록한다. 슬롯 정리, 체크섬, 도감, 기록 갱신은 유지한다. `None`은 체크섬도 갱신하지 않으므로 빈칸 검사는 표준 빈 개체와 체크섬 갱신 전의 정확한 빈 개체를 모두 검증한다. 드림 AR 서처 테이블은 `Encounters5B2W2.DreamRadar`로 이동했다.

호스트에 들어 있던 Core DLL을 `vendor/pkhex/26.12.02/PKHeX.Core.dll`에 두었다. 이 파일이 없으면 저장소의 `dist/generator-package/PKHeX.Core.dll`을 참조한다. 이전 vendor 소스는 과거 동작 조사용이다. 다음 교체 시에는 호스트와 동일한 Core의 경로와 해시를 `plugin/Directory.Build.targets`에 반영하고 전체 빌드와 `./check-slots.ps1`을 실행한다. 해시 변경만으로 API 호환성을 확인할 수 없다.

`install-plugin.ps1`은 먼저 DLL 교체를 시도하고 성공하면 `dist/generator-package`를 `dist/UltimateEditor.Generator`로 반영한다. DLL이 잠겨 있으면 PKHeX를 닫은 뒤 다시 실행한다. 실행 중인 PKHeX를 자동 종료하지 않는다. 설치 후에는 재시작한다.

**플러그인과 검색기는 반드시 같은 소스 버전으로 배포한다.** `Route`는 레코드이며 `GetTemplate`은 ID뿐 아니라 후보 목록과의 일치도 검사한다. `IsSymbol`이나 조건 설명만 바뀌어도 구 플러그인과 새 검색기를 섞으면 경로 불일치로 실패할 수 있다. 카드 로더 변경으로 식별자가 바뀌어도 마찬가지다. `PKHeX.Core.dll`은 검색기 폴더에 포함하며 호스트의 plugins에 임의로 추가하지 않는다. 플러그인의 Core 참조는 `Private=false`다.

## 재현 검사와 과거 로그

빌드된 SmokeTests를 `ultimate_editor`에서 실행하는 예시다.

```powershell
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --symbols-only '../Pokemon White.sav' '../Pokemon White 2.sav'
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --gen5-shiny-only '../Pokemon White.sav' '../Pokemon White 2.sav'
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --sv-static-only ../main_SC
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --pla-slots-only
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --pla-save ../main_PLA
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --swsh-slots-only
# 실제 소드·실드 세이브가 있으면 $savePath에 경로를 지정한다. 원본은 읽기만 한다.
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --swsh-save $savePath
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --gen9-slots-only
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --catalog-options-only '../Pokemon FireRed.sav' '../Pokemon Platinum.sav'
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --generation-only '../Pokemon FireRed.sav' '../Pokemon Platinum.sav' '../Pokemon White 2.sav'
& ./tools/dotnet/dotnet.exe run --project plugin/SmokeTests -c Release --no-build -- --gen7-dates-only
```

| 검사 또는 로그 | 범위 |
| --- | --- |
| `SymbolEncounterTests.cs` / `symbol-tests.log` | BW/BW2 불카모스와 고정 이로치 액스라이즈, 일반 야생 진화형 제외 유지, 박스 재판독·Undo |
| `Gen5ShinyTests.cs` / `gen5-shiny-tests.log` | BW/BW2 야생·선물, 성격·성별·2V·특성 1/2, 잠금, 사용 가능한 무작위 PID 카드 |
| `Static9SeedTests.cs` / `sv-kubfu.log` | SV 양쪽의 간식 전설 25종 5V 재생, 치고마 이로치·특성 제한, 스칼렛 세이브 2개의 복제본에서 4V·5V·6V·4V 2Z 반영과 재판독·Undo |
| `Static9SeedTests.cs` / `sv-fixed.log` | SV 테라파고스·복숭악동 기본값과 고정 성격·개체값 충돌, 스칼렛 세이브 2개의 복제본에서 부분 실패·공통 날짜 재검색·반영·재판독·Undo |
| `SlotAudit.cs` / `slot-audit.log` | `./check-slots.ps1`로 현재 폴더 상위와 sav 하위의 세이브를 검사한다. 별도 파일은 `-AdditionalSave`에 지정한다. |
| `SwitchSlotTests.cs` / `pla-slot-tests.log`, `pla-slot-regression.log` | 실제 PLA 및 실드 세이브 복사본, 합성 PLA·소드·실드·SV·Z-A 슬롯 검사 |
| `SwitchSlotTests.cs` / `swsh-localized-tests.log` | 실드 실세이브와 소드·실드 및 SV/Z-A 합성 세이브에서 언어별 빈 칸, ZA present=1, 기존 개체·알·이상 데이터 보호, 관리 영역 보존 |
| `CatalogOptionsTests.cs` / `catalog-options-tests.log` | 부분 성공·재검색·전부 실패 반영 차단·취소, HG 교환 50과 확장 볼, 공통 날짜 |
| `GenerationTests.cs` / `symbol-rng-regression.log` | PokeFinder 원본 테스트 벡터, FR/LG·GC·Pt·AR 생성과 기존 조건 |
| `Gen7DateTests.cs` / `assumed-prerequisites-validation.log` | 원본 WC6/7, SN/US 합성 세이브, 미확정 날짜 차단, 수동 날짜·Undo |
| `swsh-regression.log` | 39개 버전의 목록 규칙과 파이어레드·플래티넘·화이트2 세이브 주입 검사 |
| `swsh-localized-build.log` | 소드·실드 두 번째 수정 DLL 빌드, 경고 0·오류 0 |

로그는 `output`, 테스트는 `plugin/SmokeTests` 기준이다. BW/BW2의 4개 버전 검사에는 W/W2 세이브 복사본을 같은 형식의 상대 버전 B/B2로 취급하는 사례가 있다. 모든 실제 카트리지·언어·진행 상태를 망라한 것은 아니다. 6·7세대 날짜와 HG의 일부 검사도 합성 세이브를 사용한다.

## 다음 작업의 우선순위

1. **추가 실세이브에서 슬롯 검사를 반복한다.** 특히 바이올렛·레츠고와 1·2세대 실세이브, 3DS의 다른 언어·지역 조합이 필요하다. 기존 패턴과 일치하지 않는 칸은 보호한다. 검사 불일치가 발생하면 빈칸 형식부터 확인하고 종 번호만으로 허용하지 않는다.
2. **README와 라이선스 보충 문서의 기술 설명을 현재 사양에 맞춘다.** 특히 부분 성공, 교환 레벨, 심볼 예외, 취소, 격자 역산 설명을 정리한다. 라이선스 본문과 저작권 표기는 지우지 않는다.
3. **남은 5세대와 최신 세대 생성 조건을 표로 회귀검사한다.** 야생·고정·교환·배포·알별로 이로치 여부, 성별, 양쪽 특성, 0/31 IV를 시험한다. 무작위 검색 실패를 입수 불가능으로 단정하지 않고 고정 PID나 이로치 잠금을 완화하지 않는다.
4. **실패 이유와 진행 표시를 개선한다.** 조건 불일치, 구체적인 고정값, PID/IV·프레임 실패, 일반 적법성, 시간 초과를 구분한다. 대량 배치에는 현재 검색 중인 종과 남은 개체 수를 표시한다.
5. **원시 슬롯 보존과 호환성 검사를 강화한다.** ZA 등의 관리 영역을 포함한 보존 검사를 제품의 공통 가드로 확장한다. 호스트·플러그인·검색기의 Core 버전은 비교하지만 같은 Core를 참조하는 서로 다른 검색기 프로토콜까지 식별하지는 않는다.
6. **배포 기간·폼·특수 경로를 단계적으로 보강한다.** 공식 기간을 추가할 때 카드 ID·수령 게임·언어·출처를 연결한다. PKHeX 업데이트는 리플렉션, WC 로더, SCBlock, Gen5 RNG, 생성·저장 회귀검사를 수반하는 작업으로 다룬다.

새 오류를 조사할 때는 먼저 실제 로드된 게임 버전과 Core 버전, Route의 ID·종·폼·방법·장소, 생성 조건, Worker 방식, 실패 단계를 기록한다. 사용자의 실파일을 직접 덮어쓰지 않고, 일부 샘플 검사 통과를 모든 버전의 완전한 검증으로 보고하지 않는다.
