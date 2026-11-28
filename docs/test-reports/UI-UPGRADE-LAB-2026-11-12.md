# 강화 연구실 UI — 2026-11-12

## 보유 아이콘·문구 간소화 후속 — 표시 범위 PASS / 사람 검증 대기

- 사용자 요청에 따라 보유 요약에 기존 Atlas의 유닛 조각·DNA 아이콘을 추가하고, 필요 수량의 `합산` 접두사와 하단 사용 예정 설명을 제거했다. 합계 계산은 유지하여 `17 / 5`로 표시한다. 첫 재료 카드는 아이콘/명칭/수량의 중앙 세로 배치로 정리했다.
- 변경 소스: `UpgradeLabPresentation.cs`, `UpgradeLabUiTests.cs`. 서버·DTO·Flow·비용·가용성·성장세포 표시 조건·MAX 정책 변경 없음. 아이콘은 preserveAspect 및 raycastTarget=false, 삭제 설명은 Apply/Render 모두 빈문자·비활성 처리한다.
- Unity 컴파일 및 EditMode **1007/1007 PASS**, 강화 UI **34/34 PASS**, 실패·스킵 0. XML: `Client/_localbuild/UpgradeLabValidation/upgrade-material-icons-final.xml`.
- PM은 NO HTTP 미리보기 9:16 및 3:4에서 아이콘/텍스트 분리, `17 / 5`, 설명 제거와 카드 정렬을 확인했다. 겹침·잘림 발견 없음. 캡처: `Client/_localbuild/MidnightValidation/screenshots-v2/collection-20261112-173611-395.png` (9:16).
- 독립 리뷰 **PASS / Approve, 필수 수정 0**: 소스·XML·새 9:16 캡처 직접 확인. 실제 클릭·재화 소비·실기기·최종 사람 인수는 기존 잔여를 유지한다.
- Unity MCP 호출 불가, 기존 Client/SampleScene Editor로 검증. Play=false·Galaxy 1080×1920 복원, 기존 dirty Scene 미저장 보존. 커밋·푸시 없음.

## 보유량 분리·합산 카운트 후속 — 표시 범위 PASS / 사람 검증 대기

- 사용자 요청: 필요 재료 위에 해당 유닛 조각과 공용 왹져DNA의 실제 보유량을 분리 표시하고, 필요 조각 칸에는 두 보유량의 합산/서버 필요량을 표시한다.
- 변경 파일은 `UpgradeLabPresentation.cs`, `UpgradeLabUiTests.cs` 2개다. 서버·DTO·Flow·소비·가용성·Hero·HUD·강화 CTA 위치를 유지한다. 스탯 패널 하단을 조정해 보유 요약의 독립 공간을 확보한다.
- 예: 조각 2/DNA 15 보유 → 합산 17/5 → 이번 강화 사용 예정 조각 2 + DNA 3. DNA 예정량은 서버 요구값이며, 조각 예정량은 필요 조각에서 그 요구값을 뺀 표시값이다. 부족 시에는 필요한 수량 안내로 표시한다.
- 합산은 long으로 계산해 int 합계 초과를 방지한다. MAX에서도 보유량은 유지하고 필요 재료 카드만 숨긴다. 성장세포 필요 구간과 0조각 DNA 아이콘 전환은 유지한다.
- 이번 후속의 실제 클릭·소비 검증 및 사람 인수는 이전 잔여와 별개로 완료 표기하지 않는다.
- 최종 Unity 컴파일 및 EditMode **1007/1007 PASS**, 강화 UI **34/34 PASS**, 실패·스킵 0. 증거: `Client/_localbuild/UpgradeLabValidation/upgrade-material-counts-final.xml`. 서버는 이번 변경에서 수정·재실행하지 않았다.
- 실제 Editor NO HTTP 미리보기에서 조각 2/DNA 15/성장세포 필요 사례의 보유 요약, 합산 17/5, 사용 예정 조각 2+DNA 3, 스탯 4행을 9:16 및 3:4로 확인했다. 겹침·잘림 발견 없음. int-max 수량은 자동 문자열·레이아웃 경계 검증만 수행했고 해당 수량의 실제 화면 검증은 수행하지 않았다.
- 캡처: `Client/_localbuild/MidnightValidation/screenshots-v2/collection-20261112-164120-423.png` (9:16), `collection-20261112-164225-409.png` (3:4). 예시 수량이며 실제 서버 차감 증거가 아니다.
- 독립 리뷰 **PASS / Approve (표시 범위), 필수 수정 0**. 소스·XML·두 캡처 직접 확인. 실제 클릭·재화 소비·실기기·최종 사람 인수는 잔여 유지.
- 마감: Play=false 및 Galaxy 1080×1920 복원. 기존 SampleScene dirty 미저장 상태 보존. 커밋·푸시 없음.

## 재료 조건부 표시 후속 — 표시 범위 PASS / 사람 검증 대기

- 사용자 승인: 전용 조각이 부족할 때만 동일 재료 칸에서 공용 왹져DNA 대체량을 표시한다. 조각 0개면 DNA 아이콘·명칭으로 전환한다. 별도 필수 DNA 카드를 없애고, 성장세포는 서버 `RequiredGrowthCell > 0`인 경우에만 표시한다.
- 변경: `UpgradeLabPresentation.cs`, `UpgradeLabPreviewMenu.cs`, `UpgradeLabUiTests.cs`. 서버·DTO·Flow·비용·차감·강화 가능 판정은 이번 후속에서 수정하지 않는다.
- 대체 수량은 서버의 `RequiredUniversalPiece`를 그대로 표시한다. 충분/부분 대체/전체 대체/DNA 부족/성장세포 필요/최대 레벨의 NO HTTP 미리보기를 제공한다.
- 최대 레벨에는 재료 카드 대신 추가 강화 재료가 없다는 안내를 표시한다. 같은 화면 재사용 시 아이콘·문구·좌표·활성 상태를 다시 갱신한다.
- Unity MCP 호출 불가 재확인. 기존 Unity 6000.3.4f1 Client/SampleScene 및 캡처 경로로 작업 프로젝트 확인. Scene dirty 상태는 보존한다.
- 최종 Unity 컴파일 및 EditMode **1003/1003 PASS**, 강화 UI **30/30 PASS**, 실패·스킵 0. `Client/_localbuild/UpgradeLabValidation/upgrade-materials-final.xml`을 PM과 독립 리뷰가 직접 확인했다. 서버는 이번 후속에서 변경·재실행하지 않았다.
- 실제 Editor NO HTTP 미리보기: DNA 전체 대체 9:16, 부분 대체+성장세포 9:16/3:4, MAX 3:4, DNA 부족 3:4/9:16 표시를 확인했다. 카드/문구 겹침·잘림 발견 없음. 3화면비 배치와 충분 상태는 자동 테스트로도 확인한다.
- Native 캡처 (모두 `Client/_localbuild/MidnightValidation/screenshots-v2/`): `collection-20261112-154040-835.png` 전체 DNA, `collection-20261112-154223-554.png` 부분 DNA+성장세포 3:4, `collection-20261112-154415-189.png` MAX 3:4. 실제 서버 비용/소비 증거가 아닌 예시 수량이다.
- 독립 리뷰 **PASS / Approve, 필수 수정 0**: 3개 변경 소스, XML, 위 캡처 직접 확인. 비용·Flow·버튼 가용성 로직 불변.
- 입력 잔여: 작업 서버가 꺼진 상태에서 Auth 연결 실패 화면 위에 NO HTTP preview를 열었다. 활성 CTA에 held 1px 입력을 보냈으나 footer callback 문구 변화가 관찰되지 않았다. 실제 클릭 성공 또는 실제 강화 소비를 통과로 기록하지 않는다. 이번에는 입력 경로를 임의 수정하지 않았으며 기존 입력 진단·실제 소비·실기기 터치·최종 사람 인수는 잔여다.
- 마감: Play=false, Galaxy 1080×1920 복원, SampleScene 선행 dirty 미저장 보존. 서버 설정 변경·신규 실행 없음, 커밋·푸시 없음. 아래 기록은 최초 강화 연구실 작업의 검증 이력이다.

## 범위와 상태

- 사용자 승인 시안에 맞춘 영구 유닛 강화창 전용 UI. 구현·자동 테스트·범위 내 실제 화면 검증·독립 리뷰 PASS. 실제 소비·입력 잔여·사람 인수 전 전체 완료로 처리하지 않는다.
- 기준 HEAD: `7824ef2`, 브랜치: `feature/user-clan-shop-jwt-validation`.
- 직전 v9 팝업 UI 미커밋 변경을 보존한다. 관련 기존 소스 5개 백업: `Client/_localbuild/UpgradeLabValidation/pre-upgrade-lab-v9.zip`.
- 상단 HUD, 다른 팝업, Battle, 강화 가격·공식·요청 중복 방어를 변경하지 않는다.
- 사용자 승인으로 다음 레벨 스탯 표시용 서버 응답을 추가했다. 기존 계산기로 산출하고 강화 공식·비용·차감 경계는 변경하지 않는다.
- Unity MCP 도구는 현재 호출 불가. Unity 6000.3.4f1 `Client - SampleScene` 창 확인, Play=false 및 선행 Scene dirty 별표 보존. Scene/Prefab YAML 직접 수정·저장하지 않는다.

## 장식 에셋

- `Client/Assets/Resources/Lobby/Midnight/upgrade-lab-background-v1.png`
- 내장 image generation 도구 사용. 승인된 강화창 시안을 참조해 연구실과 받침대만 별도 생성했다. 캐릭터·텍스트·버튼은 이미지에 포함하지 않았다.
- 생성 원본: `C:/Users/Lee/.codex/generated_images/019f5fe6-7cc8-7902-9040-fde88c6bd457/exec-cdd27ec3-9127-4c86-bdf3-2c61ddc0e062.png`.
- 프롬프트: 승인 시안의 navy spaceship laboratory hero 영역만 16:9 장식 배경으로 생성. 모든 UI/문자/수치/캐릭터를 제거하고, 왼쪽 창의 푸른 행성·좌측 하단 cyan holographic platform·가장자리 연구 장비·금속 질감을 유지. 받침대 위는 실제 유닛 Sprite, 오른쪽은 실제 이름/레벨을 배치할 어두운 여백으로 확보. 완성 화면을 통이미지로 사용하지 않음.

## 검증 계획

- 기존 Button/Text/Image 참조, 실제 데이터, listener 및 interactable 보존.
- 중복 적용, 최대 레벨/미보유/재료 부족, 정상/누름/비활성 버튼 표면.
- 9:16, 긴 화면, 3:4 배치와 safe area.
- Unity 컴파일·EditMode 회귀, 실제 GUI, 독립 읽기 전용 리뷰.
- 실제 강화 소비 및 jjangash/kinggusi 최종 사람 인수는 별도 미실행으로 구분.
- 커밋·푸시 승인 없음.

## 구현 및 중간 검증

- 전용 `UpgradeLabPresentation`/`UpgradeLabGraphic`/`UpgradeLabButtonFeedback`: 연구실 Hero, 기존 catalog 유닛 그림, 4행 스탯 비교, 4개 재료 카드, 대칭 육각형 강화 CTA와 다층 bevel·반사·누름/비활성 표면. 텍스트와 버튼은 실제 UI다.
- `AlienUpgradeStatusResponseDto`와 `AlienUpgradeResponseDto`에 `nextStatsAvailable`, `nextLevel`, `nextAtk`, `nextMp`, `nextAtkSpeed`, `nextRange` 추가. 재료 부족이어도 preview 제공, 최대 레벨/미보유는 제공하지 않으며 강화 응답은 afterLevel의 다음을 표시한다.
- 구버전 응답에 next 필드가 없으면 이전 preview 값을 제거한다. 속도·사거리는 소수점 4자리까지 표시하고 실제 증가값만 강조한다.
- 서버 집중 23/23 및 전체 572/572 PASS. 결과: `server/build/test-results/test/TEST-*.xml`.
- Unity 1차 987개 중 986 PASS/1 FAIL: 테스트 reflection이 상속된 `OnPopulateMesh` 오버로드를 구분하지 못했다. `VertexHelper` 인자형을 명시하고 geometry 검사를 실제 bevel/face/shadow/reflection 구조로 보완했다. 1차 증거: `Client/_localbuild/UpgradeLabValidation/upgrade-lab-first.xml`.
- UI 초안에서 이름/등급/레벨이 배경 뒤에 가려지는 순서를 바로잡고 회귀 테스트를 추가했다.
- 실제 격리 서버 18085 연결의 LEGEND 1 상세에서 Lv.1→2, 공격력 50→52.25, 공격 속도 1→1.005, MP 500→515, DNA 20/5 확인. 실제 강화는 실행하지 않았다.
- 실제 production 9:16 및 3:4에서 상단 HUD 아래 배치·재료·CTA 비겹침 확인. 3:4 native: `Client/_localbuild/MidnightValidation/screenshots-v2/collection-20261112-151157-813.png`.
- 짧은 자동 click 일부는 여전히 누락된다. 뒤로가기는 held 1px 입력으로 확인했다. 이는 사람 반복 터치 성공 증거가 아니며 기존 입력 검증 잔여로 유지한다.
- NO HTTP preview 초기 native: `Client/_localbuild/MidnightValidation/screenshots-v2/collection-20261112-150354-130.png`. 실제 서버 수치 증거와 혼동하지 않는다.
- 독립 리뷰에서 서버 경계 및 3:4 native 필수 수정 0. 최종 XML·최종 정상/비활성 표면 증거를 추가 검토한다.
- 2차 Unity `upgrade-lab-final.xml` 987/987 PASS, failed/skipped 0. 이후 재료 부족 실제 미리보기에서 검은 CTA 글자의 대비 부족을 발견하여 비활성일 때만 밝은 회청색을 적용하고 활성 복귀 시 원래 색으로 복원하도록 보완했다. 전환 회귀 1개를 추가했으므로 987 결과는 최종 대비 수정 전 이력이다.
- 최종 정상 표면/실제 서버/19.5:9 native: `Client/_localbuild/MidnightValidation/screenshots-v2/collection-20261112-151816-443.png`. cyan 표면·bevel·내측 rim·사선 반사와 정확한 수치 표시를 독립 리뷰가 확인했다.

## 변경 파일 묶음

- UI: `UpgradeLabPresentation.cs`, `UpgradeLabGraphic.cs`, `UpgradeLabButtonFeedback.cs`, `AlienDetailController.cs`, `MidnightSecondaryPresentation.cs`.
- 데이터 표시: `AlienUpgradeModels.cs`, `AlienUpgradeFlow.cs`, 서버의 두 Upgrade 응답 DTO 및 `AlienServiceImpl.java`.
- 검증/등록: `UpgradeLabPreviewMenu.cs`, `UpgradeLabUiTests.cs`, `AlienUpgradeFlowTests.cs`, `LobbyMidnightSecondaryUiTests.cs`, `LobbyMidnightUiTests.cs`, `AlienUpgradeStatusApiIntegrationTest.java`, `FeatureTestCatalog.cs`, `MidnightArtworkImporter.cs`.
- 장식: `upgrade-lab-background-v1.png` 및 Unity가 생성한 해당 meta. Scene/Prefab YAML·게임 유닛 그림·게임 수치 변경 없음.
- 이전 v9 변경과 개인 Photon 설정, ProjectSettings, 패키지 meta 삭제 2건, Captures는 기존 작업으로 분리·보존했다. 현재 작업은 커밋/푸시하지 않는다.

## 최종 결과와 잔여

- 최종 Unity XML: `Client/_localbuild/UpgradeLabValidation/upgrade-lab-contrast-final.xml`, **988/988 PASS, 실패 0·스킵 0**. UpgradeLabUi 15/15, AlienUpgradeFlow 27/27, Secondary 19/19.
- 서버 전체 **572/572 PASS, 실패·오류·스킵 0**. PM과 독립 리뷰가 XML을 직접 집계했다.
- 비활성 최종 native: `Client/_localbuild/MidnightValidation/screenshots-v2/main-20261112-152415-757.png` (NO HTTP 재료 부족 fixture). 밝은 라벨 가독성 및 held 입력 후 callback 미실행 확인. 정상 표면은 위 `collection-20261112-151816-443.png`의 실제 HTTP 화면이다.
- 독립 최종 리뷰 **PASS / Approve, 필수 수정 0**. 최신 XML과 정상/비활성/실제 3:4 이미지를 직접 확인했다. 시안과 픽셀 단위 동일 또는 전체 기능 인수 완료를 뜻하지 않는다.
- 실제 강화 소비, 짧은 자동 클릭 누락 원인 확정, 사람 반복 터치/모바일 기기, 최종 사람 디자인·기능 인수는 잔여다. 최대 레벨·미보유·초상화 없는 상태는 자동 테스트로 확인했으며 최종 버전에서 각 상태의 별도 GUI 캡처는 실행하지 않았다.
- 마감: Play=false, Galaxy 1080×1920 복원, SampleScene 선행 dirty 별표 미저장 보존. 작업용 격리 서버 session 97415/PID 43668 종료, 사용자 서버 설정/8080 변경 없음. `git diff --check` PASS. 커밋·푸시 없음.
