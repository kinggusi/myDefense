# 로컬 누적 변경 dev 반영 검증 — 2026-11-29

## 범위 및 승인

- 사용자가 현재 로컬 기능 변경의 커밋, 원격 feature 푸시, PR 생성 및 dev 병합을 승인했다.
- 작업 브랜치: `feature/user-clan-shop-jwt-validation`.
- 시작 HEAD: `3a62683f64536199e9838215281226679de146e7`.
- `git fetch origin` 후 확인한 `origin/dev`: `731c3b7`. 작업 HEAD에 이미 포함되어 추가 충돌 해결은 필요하지 않았다.
- 이전에 feature에만 푸시했던 Midnight 로비/상점/콘텐츠/클랜/Quest 및 계정별 상점 재시도 보완도 dev 대상 PR diff에 포함된다.
- 신규 반영은 (1) 상세·교배·튜토리얼·인증 UI 및 강화 연구실/다음 레벨 스탯 응답, (2) 외형 등록·격리 밸런스 실험실·개발용 피해 관측이다.
- 이번 정리에서는 기능 코드를 추가 수정하지 않았다. 검증/반영 문서만 갱신했다.

## 제외하고 로컬에 보존한 파일

- `Client/Assets/Photon/Fusion/Resources/PhotonAppSettings.asset`: 개인 Photon 설정.
- `Client/ProjectSettings/PackageManagerSettings.asset`: 경고 표시 여부 및 내부 Instance ID 변경.
- `Client/ProjectSettings/UnityConnectSettings.asset`: Unity 연결 활성화 설정.
- `Client/ProjectSettings/ProjectSettings.asset`: 기존 InputSystem_Actions의 preloadedAssets 등록. 이번 기능 구현 필수 의존성으로 확인되지 않아 제외.
- Photon Fusion Intro/Menu `.unitypackage.meta` 삭제 2건: 기능 변경과 무관한 로컬 패키지 정리.
- `Client/Captures/`: 로컬 캡처 산출물.
- 위 변경은 되돌리거나 삭제하지 않는다. `.gitignore`나 개인 Photon ID도 수정하지 않는다.

## 이번 실행한 검증

- JDK 17, `server/gradlew.bat test balanceToolTest --no-daemon`: **BUILD SUCCESSFUL**.
- JUnit XML 직접 합산: 서버 **584 tests / 0 failures / 0 errors / 0 skipped**.
- BalanceTool XML 직접 합산: **84 tests / 0 failures / 0 errors / 0 skipped**.
- `convertBalance --no-daemon`: 27개 생성 파일 변환 성공, `server/src/main/resources/balance/generated` Git diff 없음.
- 신규 기능 Assets와 `.meta` 대응, 실험실 Scene script/prefab 참조, production Build Settings 제외를 독립 리뷰에서 확인했다.
- 코드/문서 `git diff --check` 통과. Unity 생성 `.meta` 일부 빈 값 뒤 공백은 그대로 보존했으며 수기 편집하지 않았다.

## Unity 검증 경계

- 이번 실행 환경에서 Unity MCP 도구는 제공되지 않았다.
- `E:/study/MyDefenseGame/Client` Unity 6000.3.4f1 Editor가 이미 실행 중인 것을 확인했으며 임의 종료하지 않았다.
- 이번 커밋 정리에서 새로운 Unity 컴파일, EditMode 전체 실행, 실제 화면 테스트 또는 Standalone 빌드는 실행하지 않았다.
- 기존 증거: 강화 UI 최종 XML **1007/1007**, 인증·보조 UI XML **966/966**(2026-11-12). 독립 리뷰가 XML을 직접 확인했다.
- 실험실 기존 증거: 집중 **87/87**, 실제 3회 측정 및 1006×659/640×480 조작 기록(2026-11-25~26). 상세는 기존 실험실 보고서를 따른다.
- 과거 기록을 이번 누적 트리에서 새로 실행한 결과로 해석하지 않는다.

## 독립 리뷰

- UI/강화/서버: **WARNING / Approve**, 필수 수정 0. 기존 계산기로 next-stats를 산출하며 가격·차감·요청 잠금 불변, 기존 UI callback 보존, 필요한 에셋 포함 확인.
- 쇼룸/외형/피해 관측: **WARNING / Approve**, 필수 수정 0. local/dev+loopback 및 prod 혼합 차단, 계정/운영 데이터 미변경, 기존 아트 fallback, 관측 예외 격리 확인.
- 컴파일 위험 평가는 기존 Unity 검증 기준 Low이며 새로운 Unity 빌드 성공을 뜻하지 않는다.
- 개발용 dev 병합 승인과 최종 기능 인수를 구분한다.

## Domain Impact / 호환성

- User/System: 로비 표시, 강화 Flow/DTO 표시 필드, 개발용 실제 스탯 조회 API.
- Battle: 기존 아트 fallback 보존, 등록 프로필 소비 및 개발용 실험실, 피해/발사 관측 연결.
- Shared: `DamagePayload.ObservationKind`는 NonSerialized 로컬 진단 필드. `AppliedDamageObservation`은 실제 HP 감소 관측 계약.
- 신규 서버 응답은 추가형 필드이며 기존 강화 공식·비용·운영 밸런스를 변경하지 않는다. DTO/RPC 파괴적 변경 없음.
- 외형 프로필은 실험실에서 소비하며 정식 Battle 자동 바인딩은 후속이다.

## 잔여 및 다음 작업

- 두 담당자의 최종 사람 인수, 실제 강화 소비·모바일 터치·Standalone Development 빌드.
- 사용자 지적 쇼룸 가독성/정보 구조 개선(이번 커밋 정리 범위 아님).
- 동료 최신 전투/생체변이 브랜치 통합 후 실험실 수치와 실제 Battle 권위 피해 비교.
- 실오픈 인증·매칭 유예는 유지하며 이번 병합을 운영 배포 승인으로 보지 않는다.
- PR 원격 검사와 실제 병합 결과는 PR 기록 및 최종 작업 보고에서 확인한다.
