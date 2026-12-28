# 왹져 디펜스 마스터 정책서

> 문서 버전: 1.0  
> 기준일: 2026-07-18  
> 대상: 기획, User/System, Battle, Shared, Unity, Spring Boot

## 0. 문서 목적과 상태 표기

이 문서는 전투, 계정 성장, 콘텐츠, 경제, 보상, 네트워크 및 도메인 경계를 한 곳에서 확인하기 위한 제품 정책 기준서다.

제품 정책이 다른 기획 문서와 충돌하면 이 문서를 우선 확인한다. 단, 저장소 안전 규칙과 작업 절차는 루트 `AGENTS.md`를 최우선으로 따른다.

정책 상태는 다음과 같이 구분한다.

- **확정**: 구현 기준으로 사용한다.
- **현행**: 현재 코드나 밸런스 데이터에 존재하지만 최종 밸런스가 아닐 수 있다.
- **권장안**: PM 1차 제안이며 승인 후 확정한다.
- **미정**: 구현 전에 추가 결정이 필요하다.

---

## 1. 게임 개요

### 1.1 기본 정보 — 확정

- 장르: 2인 협동 Merge Defense
- 클라이언트: Unity 6
- 실시간 네트워크: Photon Fusion
- 영구 데이터 서버: Spring Boot
- 일반 협동 매치: 총 80 Wave
- 핵심 재미: Kidnap, 동일 종 Merge, Mythic 선택, Mutation 계승, 2인 협동 생존

### 1.2 핵심 플레이 흐름 — 확정

```text
로비
→ 영구 Alien 획득 및 강화
→ 하트 소비 후 2인 매치 입장
→ Kidnap으로 Alien/Mutation Injector 획득
→ Injector 사용 시 즉시 변이 적용
→ 동일 종·동일 등급 Merge 및 DNA 계승
→ Legendary Merge에서 Mythic 후보 선택
→ DNA 없는 Mythic의 선택적 랜덤 변이 및 인게임 강화
→ 80 Wave 클리어 또는 팀 전멸
→ Settlement
→ 계정 보상 지급
```

### 1.3 인증·전투 운영 방향 — 2026-09-18 확정

- 계정 진입은 게스트 시작 + Google/Apple 계정 연동으로 구현한다. iOS 출시를 고려하며, 향후 로그인 필수 진입 등으로 전환할 수 있도록 진입 정책과 인증 Provider/계정 데이터를 분리한다.
- 현재 전투는 기존 Photon Fusion 유저 Host 방식으로 진행한다. 전용 전투 서버 도입·계약·출시 시점 전환은 확정하지 않는다.
- 전용 서버 전환 여부는 추후 운영 테스트에서 모바일 연결/백그라운드/Host 이탈·복구 안정성, 전투 결과 조작 위험, 서버당 동시 전투 수와 CPU/메모리/통신량, 예상 월 비용을 측정한 뒤 사용자가 판단한다.
- JWT 로그인·서버 권위 매칭/참가자 검증·영구 재화/정산 검증은 Host 방식과 별개로 구현한다. 전용 서버 보류를 이유로 이 인증 경계를 생략하지 않는다.
- 유저 Host의 전투 결과 조작 위험은 JWT만으로 제거되지 않는다. 이 신뢰 한계를 유지·기록하며, 운영 테스트 완료나 전용 서버 도입을 선행 완료로 간주하지 않는다.
- 전환이 승인되면 Battle 담당과 서버 실행·배포·장애 복구 범위를 별도로 확정한다. 상세는 `JWT_OPERATION_CONSIDERATIONS.md`를 따른다.
- 2026-10-15 사용자 결정으로 P1-5-7의 잔여 운영 작업(Google/Apple 실제 연동, 모바일 보안 저장소, production 영속 매칭·Photon identity, 운영 E2E)은 실오픈 준비 시점까지 착수를 유예한다. 기존 게스트/JWT·계정 API 보호는 유지한다. 유예는 운영 배포 승인이 아니며 공개 서비스 전에 해당 게이트를 완료해야 한다. 운영 Adapter 미구성 시 fail-closed하는 정책은 변경하지 않는다.

---

## 2. 공식 용어

| 개념 | 공식 명칭 | 금지·주의 표현 |
|---|---|---|
| 전투 중 소환 | Kidnap / 납치 | Gacha와 혼용 금지 |
| 로비 영구 획득 | Gacha / 뽑기 | Kidnap과 혼용 금지 |
| 동일 개체 합성 | Merge | 진화 계보로 표현 금지 |
| 생체변이 | Mutation | Prefix 단일 필드와 혼용 금지 |
| 생체변이 아이템 | Mutation Injector | 별도 최종 Alien이 아님 |
| 유닛 | Alien / Unit / 왹져 | Human 사용 금지 |
| 전투 임시 골드 | inGameGold | accountGold와 혼용 금지 |
| 계정 영구 골드 | accountGold | inGameGold와 혼용 금지 |
| 매치 정산 | Settlement | 단순 클라이언트 결과 화면과 구분 |

---

## 3. Alien 구성과 획득

### 3.1 전체 구성 — 확정

총 48종이다.

| 등급 | 수량 |
|---|---:|
| Normal | 7 |
| Epic | 7 |
| Unique | 7 |
| Legendary | 7 |
| Mythic | 20 |
| 합계 | 48 |

Normal~Legendary의 7종별 역할 배분은 별도 밸런스 확정이 필요하다.

#### 초기 보유 및 컬렉션 표시 (2026-09-08)

- Normal~Legendary 28종은 기존 기본 해금 정책을 유지한다.
- Mythic 1·2(canonical Alien ID 29·30)는 튜토리얼 완료 보상으로 제공한다. User/System 단계 검증·멱등 보상은 구현했으며, 실제 Battle 연습 완료 증거 연결과 전체 완주 검증은 후속이다.
- 구현은 `98_IMPLEMENTATION_TASKS.md`의 P2-7-1(정책·연습 계약), P2-7-2(서버 완료 판정·멱등 지급), P2-7-3(UI·통합 검증)으로 분리한다. 2026-10-15 User/System 1차로 진행 영속 API·멱등 보상·선택 진입 안내 UI를 추가했다. Battle 연습 Launcher/Verifier는 미연결 상태로 안전하게 차단되며 실제 완주 E2E는 후속이다. 테스트 미리보기 지급을 운영 튜토리얼 완료로 간주하지 않는다.
- 2026-10-15 승인된 튜토리얼 기본 흐름은 `짧은 연습 전투(Kidnap → 빈칸 이동 → 동일 종 Merge) → 로비 내 유닛·강화 안내 → Mythic 1·2 완료 보상 → 신화 교배 위치 안내 → 자유 플레이`다. 연습 전투는 무료이며 일반 보상·Quest와 분리하고 강화는 실제 재료 소비 없이 안내만 한다. `나중에 하기`는 가능하나 완료해야 보상을 지급하며 기존 계정은 선택 진입한다. 중단 후 이어하기, 계정당 보상 1회, 기존 보유 레벨·조각 보존을 적용한다. 1차 보상은 미보유만 기존 UserAlien 생성기(Lv.1·조각0)를 사용하고 기보유 대체 보상은 추가하지 않는다. 완료 증거·연습 보드 재개 세부는 후속 계약이며 [튜토리얼 정책](policies/TUTORIAL_POLICY.md)에서 구현 기본값과 미정을 구분한다.
- 현재 UI·교배 테스트에서는 local 프로필의 `mydefense.collection.tutorial-mythic-preview-enabled=true`로 29·30을 Lv.1·조각0으로 기본 해금한다. dev는 명시적으로 설정해야 하며 무프로필/prod/production은 이 테스트 지급을 차단한다.
- 기존 보유자의 레벨·조각을 초기화하거나 중복 지급하지 않는다. 개발용 지급 설정을 끌 때 이미 지급한 테스트 보유 정보를 자동 삭제하지 않는다.
- 내 유닛 목록은 일반 등급 및 보유 Mythic을 먼저 표시하고, 미해금 Mythic은 하단의 별도 구역에 4열로 모은다. 해금한 Mythic은 보유 구역으로 이동하며 양쪽에 중복 표시하지 않는다.

### 3.2 Mythic 영구 획득 풀 — 확정

- 상점 Gacha에서는 일반 Mythic 18종이 등장한다.
- 로비 Breeding에서는 Mythic 20종이 등장한다.
- Mythic 20종 중 2종은 Breeding 전용이다.
- Breeding 전용 2종은 Gacha에서 등장하지 않는다.
- Breeding 전용 2종은 낮은 확률과 전용 연출을 사용한다.
- 미해금 Mythic 조각을 획득하면 해금 정책에 따라 해금한다.
- 해금 후 남은 초과 조각은 해당 Mythic 조각으로 보관한다.

### 3.3 고정 진화 계보 금지 — 확정

- `evolutionTargetId`가 Merge 결과를 결정해서는 안 된다.
- Normal~Legendary Merge 결과는 다음 등급 전체 풀에서 결정한다.
- `evolutionTargetId`가 데이터에 남아 있더라도 게임 규칙에는 사용하지 않는다.

---

## 4. 전투 필드와 슬롯

### 4.1 개인 필드 — 확정

- 플레이어마다 `4 x 6`, 총 24칸의 개인 보드를 가진다.
- Alien과 Mutation Injector는 각각 한 칸을 차지한다.
- 두 개인 필드 사이의 한 줄 통로는 양쪽 순환 경로가 공유한다.
- 일반 Monster와 Boss 모두 각 플레이어 시점에서 자기 필드 왼쪽 아래 포털에서 등장해 테두리를 따라 순환한다. Boss 전용 중앙 왕복 경로는 사용하지 않는다.
- 협동 Boss는 두 필드에서 동시에 공격할 수 있다. 체력, 제한 시간, 처치 판정과 보상은 한 개체 기준으로 공유한다.

### 4.2 배치와 이동 — 확정

- 빈칸이 없으면 Kidnap할 수 없다.
- Kidnap 결과는 공통 오름차순 Grid 순서의 첫 빈칸에 배치한다.
- Alien과 Mutation Injector는 빈칸으로 이동할 수 있다.
- B를 A로 드래그해 Merge하면 결과는 A 위치에 생성한다.
- Mutation Injector는 Alien 위로 드래그해 사용한다.

### 4.3 개인 필드 탈락 — 확정

- 개인 필드의 살아 있는 Monster가 100마리에 도달하는 즉시 해당 플레이어가 탈락한다.
- 경고 기준은 80마리, 위험 기준은 90마리다.
- 탈락 플레이어는 조작을 중단하고 관전한다.
- 해당 필드에는 신규 Monster를 Spawn하지 않는다.
- 이미 존재하는 Monster는 제거하지 않는다.
- 남은 플레이어가 기존 Monster까지 처리할 수 있다.

### 4.4 전투 상태 — 확정

`PlayerBattleState`:

- `ACTIVE`
- `ELIMINATED`
- `SPECTATING`

`MatchState`:

- `RUNNING`
- `CLEARED`
- `FAILED`

`PlayerConnectionState`:

- `CONNECTED`
- `DISCONNECTED`

상태 전이는 `ACTIVE → ELIMINATED → SPECTATING`, `CONNECTED ↔ DISCONNECTED`, `RUNNING → CLEARED 또는 FAILED`를 사용한다.

- `ELIMINATED`는 개인 필드 Monster 100마리 도달로 탈락이 확정된 상태다.
- `SPECTATING`은 탈락 후 조작이 차단된 채 매치에 남아 관전하는 상태다.
- `ELIMINATED`와 `SPECTATING`에서는 모두 전투 조작과 해당 필드 신규 Monster Spawn을 허용하지 않는다.
- 연결 상태는 전투 상태 및 매치 상태와 별도로 관리한다.
- 일시적인 연결 종료를 `ELIMINATED`, `FAILED` 또는 최종 이탈로 처리하지 않는다.
- 명시적 이탈과 매치 종료 시점까지 미복귀한 참가자의 보상 자격은 Settlement에서 별도로 판정한다.

---

## 5. Kidnap

### 5.1 결과 확률 — 확정

- Normal Alien: 99.5%
- Mutation Injector: 0.5%
- Kidnap으로 얻는 Alien은 노말로 한정한다. 상위 등급은 Kidnap에서 직접 나오지 않는다.
- Injector 종류는 동일 확률
- Mutation 꽝형은 Injector로 등장하지 않는다.

### 5.2 비용 — 현행 1차값

```text
Kidnap 비용 = 50 + 누적 성공 횟수 × 10
```

- 시작 비용은 50 inGameGold다.
- Wave가 바뀌어도 누적 횟수와 비용은 초기화하지 않는다.
- 일반 협동 모드의 사용 횟수 제한은 없다.
- 비용은 `BalanceConfig` 또는 공통 Balance JSON에서 관리한다.
- 무한 모드의 장기 비용 공식은 일반 협동 모드와 분리할 수 있다.

### 5.3 전투 중 유닛 판매 — 검증 중

- 본인 필드의 Alien을 한 번 누르면 해당 유닛 위에 상세창이 바로 열린다. 다른 유닛을 누르면 상세 대상이 바뀌고 X나 빈칸을 누르면 선택이 해제된다. 드래그 중에는 창을 숨긴다.
- 상세창에서 판매를 누르면 금액이 표시된다. 4초 안에 한 번 더 눌러 확정한다. 상세창의 변이·재변이는 선택한 칸에만 적용하며 별도 확인 없이 한 번에 요청한다.
- 임시 판매가는 노말 25 G, 에픽 50 G, 유니크 100 G, 레전더리 200 G, 미스틱 400 G다. 밸런스 확정 전의 검증값이다.
- 판매 대금은 본인 전투 골드로만 지급한다. 해당 칸과 계승 DNA는 비우며 누적 Kidnap 횟수와 다음 비용은 그대로 유지한다. 로비 보유 상태는 바뀌지 않는다.
- Mutation Injector는 판매할 수 없다. 관전, 연결 해제, 미스틱 선택 중이거나 전투가 종료된 경우에는 판매할 수 없다.

---

## 6. Merge와 Legendary Mythic 선택

### 6.1 기본 Merge — 확정

- Normal~Legendary 구간에서만 Merge한다.
- 동일 Alien 종이면서 동일 등급인 두 Alien만 Merge할 수 있다.
- 서로 다른 종 또는 서로 다른 등급은 Merge할 수 없다.
- Normal~Unique 결과는 다음 등급 전체 풀에서 랜덤 선택한다.
- 재료의 변이 DNA는 아래 규칙으로 결과 Alien에 계승한다.

### 6.2 DNA 계승 — 확정

| 재료 A | 재료 B | 결과 DNA |
|---|---|---|
| NONE | NONE | NONE |
| A | NONE | A |
| NONE | A | A |
| A | A | A |
| A | B | A 또는 B, 각각 50% |

동일 종·동일 등급이면 서로 다른 DNA끼리도 합성할 수 있다. 계승한 한 종류의 효과를 즉시 한 번만 적용하되 미해금 Mythic은 DNA만 보존한다(§7.2).

### 6.3 Legendary Merge — 확정

- Legendary + Legendary Merge는 개인 해금 수에 관계없이 전투용 Mythic 전체 풀을 사용한다. 교배 전용 제외 설정은 유지한다.
- 서로 다른 Mythic 후보 3종을 제시한다.
- 플레이어는 후보 중 한 종을 선택한다.
- 후보 리롤은 해금 수와 무관하다. 최대 3회 이내에서 설정된 횟수·비용을 따르며 직전 화면의 세 종을 제외한다.
- 한 후보 화면 안에서 같은 Mythic을 중복 제시하지 않는다.
- 최종 선택한 Mythic은 Merge 대상 위치에 생성한다.
- 미해금 Mythic도 선택·시간 초과 자동 선택·기본 공격·고유 스킬 사용이 가능하다. 전투 선택은 영구 해금을 지급하지 않는다.
- Merge 자체에는 별도의 골드 비용이 없다.

### 6.4 Legendary 선택 설정 (COOP_STANDARD)

- 현재 밸런스 데이터는 첫 후보 3종 → 무료 리롤 1회 → 전투 골드 100 리롤 1회다.
- 선택 제한은 10초이고 시간 초과 시 첫 후보를 선택한다. 선택 중에도 전투가 진행된다.
- 이후 후보는 직전 화면만 제외하므로 첫 화면의 후보가 세 번째 화면에 다시 등장할 수 있다.

---

## 7. Mutation

### 7.1 Mutation Injector — 확정

- Kidnap에서 낮은 확률로 필드에 등장한다.
- Alien처럼 한 슬롯을 차지한다.
- Normal~Legendary 및 전투 진입 시 해당 플레이어가 해금한 Mythic에만 사용할 수 있다.
- 사용 즉시 DNA와 변이 효과를 적용한다. 미해금 Mythic에는 인젝터·최초 변이·재변이를 모두 거부하며 아이템과 골드를 소모하지 않는다.

### 7.2 DNA 보유 Mythic — 확정

- 해금 Mythic은 계승 DNA가 즉시 무료로 적용된다. 미해금 Mythic은 계승한 DNA를 봉인(SEALED)해 보존하고 스탯·공격·연출·경제 효과는 적용하지 않는다. 판정 기준은 전투 입장 시점의 플레이어별 영구 해금 정보다.

### 7.3 DNA 없는 순수 Mythic — 확정

- 해금된 Mythic에만 최초 Mutation 버튼을 활성화한다.
- 버튼을 누르면 300 inGameGold를 소비한다.
- 꽝형을 포함한 Mutation 풀에서 랜덤으로 하나를 활성화한다.

### 7.4 재변이 — 확정

- 이미 Mutation된 Mythic도 재변이할 수 있다.
- 비용은 `600 → 1,200 → 2,400 → 4,800` 순서로 증가한다.
- 이후 재변이 비용은 4,800으로 고정한다.
- 현재 적용 중인 Mutation은 후보에서 제외한다.
- 재변이하면 반드시 다른 Mutation을 획득한다.
- Injector로 확정한 Mutation도 재변이할 수 있다.

### 7.5 Mythic에 Injector 사용 — 확정

- 해금된 Mythic은 DNA 유무에 관계없이 인젝터를 무료로 적용하며, 기존 변이가 있으면 교체한다.

### 7.6 Mutation 8종 — 확정

1. 광역형
2. 단일 Boss형
3. 공격속도형
4. 지속 피해형
5. 경제형
6. 도박형
7. 상태 이상형
8. 꽝형

각 Mutation은 다음 요소를 가진다.

- 강한 장점 1개
- 보조 장점 1개
- 명확한 단점 1개
- 외형 변화 1개

canonical Mutation ID와 전투 메커니즘은 다음처럼 고정한다.

| Mutation ID | 역할 | 전투 핵심 효과 |
|---|---|---|
| `GIANT` | 광역형 | 기본 공격 적중 지점 주변에 감쇠 광역 피해 |
| `BERSERK` | 단일 보스형 | Boss 대상 단일 피해 배율 증가 |
| `SWIFT` | 공격속도형 | 공격속도 증가 |
| `TOXIC` | 지속 피해형 | 적중 대상에 권위적 DoT 적용 |
| `GREEDY` | 경제형 | 적중 기반 개인 인게임 Gold 획득 |
| `OBESE` | 도박형 | 결정적 확률 판정으로 약/강 피해 중 하나 적용 |
| `FROZEN` | 상태 이상형 | 적중 대상 이동속도 감소 |
| `BLANK` | 꽝형 | 전투 효과 없음, Injector 풀에서는 제외 |

수치와 확률은 `MutationSpec` Excel 시트와 canonical `mutation-spec.json`만을 원천으로 사용한다. State Authority가 판정하며 클라이언트는 피해량, 확률, Gold를 임의 결정하지 않는다.

### 7.7 꽝형 조합 보상 — 확정

- Injector에서는 등장하지 않는다.
- DNA 없는 Mythic의 최초 랜덤 Mutation과 재변이에서는 등장할 수 있다.
- 꽝형 2개 수집 시 merge가 가능하다.(+레전더리 + 레전더리 merge로 본다. 꽝형끼리만 merge 가능)
- 꽝형 2개 merge시 기존 레전더리 merge와 동일하게 후보 3종 선택

---

## 8. 전투 피해와 Stat 경계

### 8.1 책임 — 확정

```text
Alien + Skill + 영구 성장 + Active Mutation
→ User/System StatCalculator
→ AlienAttackSnapshot / DamagePayload
→ Battle Target Search / Projectile / Hit
→ IDamageable.ApplyDamage(payload)
```

- User/System은 피해량과 스탯을 계산한다.
- Battle은 대상을 선택하고 충돌·Hit을 판정한다.
- Battle은 피해 공식을 중복 구현하지 않는다.
- 시각 이펙트 크기와 실제 판정 범위를 분리한다.

### 8.2 Shared 계약 — 목표

- `DamagePayload`
- `IDamageable`
- `ITargetProvider`
- `HitEvent`
- `AlienAttackSnapshot`

---

## 9. Wave, Monster, Boss

### 9.1 기본 규칙 — 확정

- 일반 협동 매치는 80 Wave다.
- Boss는 10 Wave마다 등장한다.
- Boss 제한시간 초과 시 전체 매치는 즉시 `FAILED`다.
- Wave, Spawn, Monster 수치와 Boss 제한시간은 Balance 데이터로 관리한다.

### 9.2 1차 Wave 스폰 권장안 — 승인 전

개인 필드당 기준이다.

| Wave | 일반 스폰 수 | Elite 비율 |
|---|---:|---:|
| 1~9 | 12~16 | 0% |
| 11~19 | 18~22 | 5% |
| 21~29 | 24~28 | 10% |
| 31~39 | 30~34 | 15% |
| 41~49 | 36~40 | 20% |
| 51~59 | 42~46 | 25% |
| 61~69 | 48~52 | 30% |
| 71~79 | 54~60 | 35% |

- 목표 매치 시간 권장안은 VIP권 유무에 따라 상이하다. 
- 최종 Spawn 수는 실제 전투 시뮬레이션과 2클라이언트 테스트 후 확정한다.
- 배율 모드 설정 가능(VIP 또는 프리미엄 결제 시 최대 3배까지 빨라질 수 있다.)
- 각 플레이 타임 : 일반 = 20분 ~ 25분, VIP권 = 10~15분

### 9.3 난이도 목표 — 권장안

- 권장 스펙에서 다음 Wave 시작 전 현재 Monster의 85~95% 처리
- 일반 Monster 평균 처치시간: 2~4초
- Elite 평균 처치시간: 8~12초
- Boss는 권장 스펙에서 제한시간의 70~85% 사용
- 화력 부족이 누적되면 80/90 경고 구간을 지나 100마리 탈락으로 이어짐

---

## 10. 협동 인게임 골드

### 10.1 지급 원칙 — 확정

- Monster가 어느 개인 필드 또는 공용 Lane에서 처치되든 양쪽 플레이어에게 동일한 처치 골드 100%를 각각 지급한다.
- 마지막 공격자가 누구인지는 골드와 무관하다.
- Kill과 Support Kill은 통계와 Settlement 기록에만 사용한다.
- 탈락 후 관전 중인 플레이어에게도 골드를 계속 지급한다.
- 일시적인 연결 종료 중에도 세션과 골드 장부를 유지하고 골드를 계속 지급한다.
- 매치 종료 전에 재접속하면 누적 골드와 전투 상태를 복구한다.

### 10.2 처치 골드 — 1차 권장안

| 대상 | 플레이어별 지급 골드 |
|---|---:|
| Normal Monster | 8 |
| Elite Monster | 20 |
| Wave 10 Boss | 200 |
| Wave 20 Boss | 300 |
| Wave 30 Boss | 450 |
| Wave 40 Boss | 650 |
| Wave 50 Boss | 900 |
| Wave 60 Boss | 1,200 |
| Wave 70 Boss | 1,600 |
| Wave 80 Boss | 2,500 |

이 수치는 승인과 플레이 테스트 전이며 Balance 데이터에서 조정한다.

### 10.3 인게임 골드 소비 목표 — 권장안

| 소비처 | 목표 비중 |
|---|---:|
| Kidnap | 50~60% |
| 인게임 강화 | 20~25% |
| Mutation 활성화·재변이 | 10~20% |
| 비상 보유 | 5~10% |

---

## 11. 인게임 강화

인게임 강화는 매치 종료 시 초기화되는 성장이다.

### 11.1 도입 방향 — 권장안

개별 Alien 강화 대신 플레이어 전체에 적용하는 두 계통을 사용한다.

- 일반 공명: Normal~Legendary 전체 강화
- 신화 공명: Mythic 전체 강화

| 계통 | 단계별 누적 공격력 | 단계별 비용 확정값 |
|---|---|---|
| 일반 공명 | +5%, +10%, +15%, +20%, +25% | 400, 800, 1,400, 2,200, 3,200 |
| 신화 공명 | +8%, +16%, +24%, +32%, +40% | 800, 1,600, 2,800, 4,400, 6,500 |

- 위 표를 P1 구현 확정값으로 사용한다.
- 공격속도는 단계당 누적 1%씩, 5단계에서 총 5%를 추가한다.
- 사거리는 인게임 공통 강화로 올리지 않는다.
- 매치마다 0단계에서 시작하며 NORMAL 트랙은 Normal~Legendary, MYTHIC 트랙은 Mythic에만 적용한다.

---

## 12. 계정 영구 경제와 재화

### 12.1 재화 체계 — 기획 기준

| 재화 | 용도 |
|---|---|
| accountGold | Alien 강화, Mutation 성장, 계정 연구 |
| gem | Breeding 시간 단축, 스킨, 편의, 하트 충전 |
| heart | 일반 게임 및 일부 콘텐츠 입장 |
| Alien 조각 | 해당 Alien 해금 및 강화 |
| 왹져 DNA | 부족한 Alien 조각 대체 |
| 성장 세포 | Alien 고레벨 강화·돌파 |
| 변이 촉매 | Mutation 고레벨 강화·돌파 |

### 12.2 명칭 원칙 — 권장

- 기존 코드·JSON 필드 `universalPiece`의 표시명은 `왹져 DNA`를 사용한다.
- 코드 `growthCell`의 표시명은 `성장 세포`를 사용한다.
- 코드 `mutationCatalyst`의 표시명은 `변이 촉매`를 사용한다.
- 직렬화 하위 호환을 위해 `universalPiece` 필드명은 바꾸지 않고 Unity 표시 문자열만 `왹져 DNA`로 통일한다.
- 서버·DTO·Unity에서 `inGameGold`와 `accountGold`를 명시적으로 구분한다.

### 12.3 영구 Alien 강화 — 현행 방향

- 특정 Alien 조각과 accountGold를 사용한다.
- 부족한 전용 조각은 왹져 DNA로 일부 대체할 수 있다.
- 고레벨 구간은 성장 세포를 추가로 사용한다.
- 영구 Alien 레벨과 전투 중 Merge 등급은 별개다.

### 12.4 영구 강화 밸런스 — 권장안

- 최대 레벨: 50
- 공격력: 레벨당 약 4.5%
- 공격속도: 레벨당 약 0.5%, 총 +25% 제한
- 사거리: 영구 공통 성장 제외
- 10/20/30/40레벨에서 돌파 보정

```text
공격력 배율
= 1 + 0.045 × (레벨 - 1) + 0.08 × 돌파 횟수
```

| 레벨 | 강화 1회 골드 권장 범위 | 목표 소요 시간 |
|---|---:|---|
| 1~10 | 500~3,000 | 전투 1~3회 |
| 11~20 | 4,000~12,000 | 약 1일 |
| 21~30 | 15,000~35,000 | 1~2일 |
| 31~40 | 40,000~80,000 | 2~4일 |
| 41~50 | 90,000~180,000 | 3~7일 |

최종 수치는 최고 해금 맵의 일일 기대 수입을 먼저 정한 뒤 역산한다.

---

## 13. 로비 Breeding

### 13.1 현재 서버 정책 — 현행

- Mythic 부모 2종을 선택한다.
- 부모 Alien은 소모하지 않는다.
- 부모 Alien은 전투와 다른 비-Breeding 콘텐츠에서 계속 사용할 수 있다.
- 현재 서버는 같은 부모 Alien을 둘 이상의 Breeding 슬롯에 동시에 등록하지 못하게 한다.
- Breeding 슬롯만 점유한다.
- 결과 수령 전에는 결과 Mythic을 숨긴다.
- 중복 결과는 해당 Mythic 조각 30개를 지급한다.
- 처리 시간은 현재 Balance 기준 24시간이다.
- 슬롯은 총 3개다.
- 1번 슬롯은 기본 제공한다.
- 2번 슬롯은 계정 레벨 30 또는 gem 5,000으로 영구 해금한다.
- 3번 슬롯은 gem 10,000으로 영구 해금한다.
- 2번 슬롯을 gem으로 먼저 해금한 뒤 레벨 30을 달성해도 환급하지 않는다.
- 시작·수령 요청은 멱등 처리해야 한다.
- 동일 Mythic 두 마리 조합 불가
- 모든 무순서 부모 조합 190개는 고정된 일반 Mythic 후보 5종을 가진다.
- 각 조합의 일반 후보 5종은 각각 19.2%, Breeding 전용 Mythic 19·20은 각각 2%다.
- `A+B`와 `B+A`는 같은 조합으로 처리한다.
- 10분 단축마다 Diamond 100개를 사용하며, 남은 시간은 올림 단위로 계산한다.
- 조합표와 확률은 공개하며 canonical Excel과 공개용 이미지에서 동일하게 관리한다.

### 13.2 후속 정책

- Breeding 포인트 천장은 최초 출시 범위에서 사용하지 않는다.
- 전용 획득 연출과 조합표 인게임 열람 UI는 후속 시각 작업에서 강화한다.

---

## 14. 행성 스테이지·맵

### 14.1 콘텐츠 방향 — 1차 확정

진행 순서는 다음과 같다.

```text
해왕성 → 천왕성 → 토성 → 목성 → 화성 → 지구 → 금성 → 수성 → 태양
```

- 태양은 종결 콘텐츠 맵이다.
- 단순 HP 상승뿐 아니라 행성별 연출에 차별점을 둔다.
- 이전 행성 클리어를 다음 행성 해금 조건으로 사용한다.
- 해왕성은 신규 계정의 기본 해금 행성이다.
- 서버가 `ACCEPTED`한 `VICTORY`이고 `finalWave=80`일 때, 명시적으로 이탈하지 않은 참가자에게 다음 행성을 멱등 해금한다.
- 매치 입장 행성은 trusted 2인 roster의 두 참가자가 모두 해금한 상태여야 한다.
- trusted roster 확정 시 두 참가자의 Heart를 각각 1개 차감한다.
- 동일 `battleSessionId + mapId + playerSlot roster` 재요청은 기존 입장 예약을 반환하고 Heart를 다시 차감하지 않는다.
- 매칭 실패, Session 실패, `SERVER_ABORTED`만 trusted 서버 경로에서 Heart를 멱등 반환한다. 일반 패배·사용자 이탈은 반환하지 않는다.
- `battleSessionId`가 동일한데 행성 또는 참가자 구성이 다르면 입장 충돌로 거부한다.

### 14.2 행성별 1차 전투 배율 — P1 확정

공통 80 Wave 템플릿에 행성별 배율을 적용한다. `9 × 80` 행을 복제하지 않으며 Wave 구성과 행성 난이도를 분리한다.

| 맵 | HP 배율 | 이동속도 배율 |
|---|---:|---:|
| 해왕성 | 1.00 | 1.00 |
| 천왕성 | 1.35 | 1.03 |
| 토성 | 1.80 | 1.06 |
| 목성 | 2.40 | 1.09 |
| 화성 | 3.20 | 1.12 |
| 지구 | 4.30 | 1.15 |
| 금성 | 5.80 | 1.18 |
| 수성 | 7.80 | 1.21 |
| 태양 | 11.00 | 1.25 |

- Boss HP는 해당 행성·Wave 일반 HP 배율에 추가로 3배(태양만 2.7배)를 적용한다. 정식 W10~80에 공통 적용하며 비교용 단축안 SHORT_V1의 보스 체력은 이전 기준을 유지한다.
- Boss는 Wave 10·20·30·40·50·60·70·80에 `BOSS_SHARED`로 정확히 1마리 생성한다.
- 일반·Elite는 `EACH_FIELD`로 생성한다.
- 태양은 별도 잠금이 아니라 최고 배율과 패턴으로 사실상 종결 난이도를 만든다.

### 14.3 기존 권장 전투력·보상 참고표

| 맵 | 권장 전투력 지수 | 클리어 accountGold |
|---|---:|---:|
| 해왕성 | 100 | 1,000 |
| 천왕성 | 150 | 1,400 |
| 토성 | 225 | 2,000 |
| 목성 | 340 | 2,800 |
| 화성 | 510 | 4,000 |
| 지구 | 770 | 5,600 |
| 금성 | 1,150 | 7,800 |
| 수성 | 1,730 | 11,000 |
| 태양 | 2,600 | 16,000 |

Monster HP는 고정 감각값이 아니라 권장 팀 DPS와 목표 처치시간으로 계산한다.

```text
일반 HP = 권장 팀 DPS × 목표 생존시간 ÷ 동시 공격 대상 수
Boss HP = 권장 팀 DPS × 목표 전투시간 × 기믹 보정
```

---

## 15. 일일 콘텐츠

### 15.1 콘텐츠 구성 — 1차 확정

| 콘텐츠 | 주요 보상 | 전투 특징 |
|---|---|---|
| 배양 구역 | 성장 세포 | 다수의 약한 적 |
| 변이 연구소 | 변이 촉매 | 상태 이상·Boss |

- 각 콘텐츠는 5개 Stage로 구성한다.
- 각 콘텐츠는 하루 3회 무료 입장하며 횟수는 콘텐츠별로 독립 관리한다.
- 입장 횟수는 한국 시간(KST) 자정에 초기화한다.
- 기본 보상은 확정 지급한다.
- 최초 클리어 시 해당 Stage 기본 보상과 같은 양을 1회 추가 지급한다.
- 클리어한 Stage만 소탕할 수 있다.
- Stage 1은 기본 해금이며 이전 Stage를 클리어해야 다음 Stage가 열린다.
- 입장 시 횟수를 차감하고 일반 실패·사용자 이탈은 소모한다.
- 매칭 실패·Session 실패·`SERVER_ABORTED`만 trusted 서버 경로에서 멱등 반환한다.
- 입장·결과·반환·소탕 요청은 요청 ID 장부로 중복 차감·중복 보상을 막는다.

### 15.2 1차 재료 보상 확정안

| Stage | 성장 세포 | 변이 촉매 |
|---:|---:|---:|
| 1 | 5 | 3 |
| 2 | 8 | 5 |
| 3 | 12 | 8 |
| 4 | 17 | 12 |
| 5 | 24 | 17 |

정확한 요구량과 공급량은 고레벨 강화 소요 일수를 기준으로 함께 조정한다.

- 표의 값은 재클리어·소탕 기본 보상이다.
- 최초 클리어 총 지급량은 표의 2배다.
- canonical 원본은 `balance/source/balance-data.xlsx`의 `DailyContent` 시트이며 서버는 생성된 `daily-content.json`을 읽는다.
- 실제 배양 구역·변이 연구소 전투와 trusted 결과 Adapter는 각각 P2-2-2·P2-2-3 Battle 작업으로 연결한다.

### 15.3 1차 전투 Stage 규칙

| Stage | Wave 수 | 제한시간 |
|---:|---:|---:|
| 1 | 3 | 120초 |
| 2 | 4 | 150초 |
| 3 | 5 | 180초 |
| 4 | 6 | 210초 |
| 5 | 7 | 240초 |

- 두 콘텐츠는 솔로 전투이며 단일 `Battle.unity`를 재사용한다.
- Player 1 Board와 Lane만 활성화하고 Player 2 Board/Lane은 완전히 비활성화한다.
- Kidnap·Merge·Mutation·공명·전투 Gold 규칙은 일반 전투와 같되 Player 1만 소유한다.
- 배양 구역의 canonical `mapId`는 `DAILY_CULTIVATION_ZONE`이며 다수의 약한 일반 Monster만 사용하고 Boss와 상태 이상은 없다.
- 변이 연구소의 canonical `mapId`는 `DAILY_MUTATION_LAB`이며 일반·Elite Monster, Wave 단위 상태 이상, 각 Stage 마지막 Wave의 Boss를 사용한다.
- 1차 상태 이상은 `ATTACK_SPEED_DOWN`, `ATTACK_DOWN`이다. 값은 감소 비율이며 해당 Wave에만 적용하고 다음 Wave 전환 시 제거한다.
- 전투 수치는 `balance/source/balance-data.xlsx`의 `DailyBattleStage` 시트가 canonical 원본이며 `daily-battle-stage.json`으로 생성해 Spring과 Unity가 동일하게 읽는다.
- 전투 입장 문맥은 `schemaVersion`, `runId`, `battleSessionId`, `contentType`, `stage`, `mapId`, `balanceVersion`, `contentHash`를 사용한다. `sessionSource`는 클라이언트가 제출하지 않고 서버가 확정한다.
- 일반 행성 Settlement와 Daily Result 제출 경로는 분리하며 State Authority만 결과를 제출한다. 운영 trusted Adapter가 없으면 결과 처리는 fail-closed한다.
- 환경·재질·조명·배경은 Development placeholder Profile로 먼저 구현할 수 있으며 최종 Asset은 사람 비주얼 검증을 거친다.

---

## 16. 무한 Wave 랭킹 콘텐츠

### 16.1 목적 — 기획 방향

- 일반 80 Wave와 분리된 순위 경쟁 모드다.
- 개인과 2인 협동 랭킹을 분리한다.
- 시즌 단위로 초기화한다.
- 구간별 도달 보상을 지급한다.

### 16.2 집계 우선순위 — 권장안

1. 최고 도달 Wave
2. Boss 처치 수
3. 해당 Wave 도달 시간

### 16.3 운영 원칙 — 권장안

- 동일 Balance Version끼리만 집계한다.
- 하루 무료 입장권 1장을 권장한다.
- 상위 몇 명만 전투력 보상을 독점하지 않도록 구간 보상을 중심으로 한다.
- Settlement에 비정상 골드, 킬, Wave 진행 검증을 포함한다.
- 영구 보상 지급 전 서버가 신뢰된 matchmaking/session authority에서 관측한 2인 roster와 Settlement 참가자·맵·Balance 식별자를 대조한다. 공개 Attack Snapshot 조회는 roster 등록 side effect를 가져서는 안 된다.
- `highestClearedWave`까지의 canonical WaveSpawn을 기준으로 Monster별 총 Kill과 Boss Kill을 재계산하며, 요약이 일치하지 않으면 영구 보상을 지급하지 않는다.
- 현재 roster 저장소는 4시간 TTL의 서버 프로세스 메모리 기반이므로 만료 또는 전투 중 서버 재시작 시 Settlement를 안전하게 거부한다. 운영 Match 서비스 도입 시 인증된 영속 Session roster로 교체한다.
- 무한 모드 전용 Kidnap 비용과 Monster 성장 공식을 사용한다.
- wave당 1분의 제한시간을 가지고 제한시간이 지나기 전에 소탕 시 바로 다음 wave 진행
- 개인전이다.

---

## 17. 길드 콘텐츠

로비 표시명은 클랜이며 `98_IMPLEMENTATION_TASKS.md`의 P3-1-1(1차 정책), P3-1-2(서버 본기능), P3-1-3(클랜 탭 UI·통합 검증)으로 관리한다. 기존 탭이 있다는 사실은 본기능 구현 완료가 아니다.

### 17.0 클랜 1차 확정 — 2026-11-02

- 가입 Lv.10, 생성 accountGold 50,000, 최대 30명, 계정당 1클랜이다.
- 클랜장이 자유 가입/승인제를 선택한다. 탈퇴·추방 후 재가입 대기는 24시간이다.
- LEADER/DEPUTY/MEMBER 역할을 사용한다. 클랜장은 설정·위임·혼자일 때 해산, 부클랜장은 가입 승인·일반 멤버 추방을 담당한다. 다른 멤버가 있으면 클랜장은 위임 후 탈퇴한다.
- 검색·소개·공지·멤버 목록을 제공한다. 출석·기부·채팅·클랜 Boss·상점·시즌 경쟁은 이번 1차에서 제외한다.
- 서버·정책 1차 후 승인된 P3-1-3 기존 클랜 탭 UI를 구현해49개 집중 테스트·독립 리뷰 및 일부 실제HTTP 화면 검증을 통과했다. 역할변경 등 실제HTTP 잔여·실사용 드래그·사람 인수가 남아 부분 완료다. 전체Unity 기존Battle hash1실패도 유지한다. 세부 구현 기본값·API·동시성·검증 경계는 [클랜 정책](policies/CLAN_POLICY.md)에서 사용자 승인 정책과 구분한다.

### 17.1 단계별 권장 범위

1. 클랜 생성·가입·권한·검색·소개·공지·멤버 목록 (1차 확정), 출석·기부는 후속
2. 주간 누적 피해형 길드 Boss
3. 길드 상점
4. 길드 시즌 랭킹
5. 길드 대항전

초기 길드 Boss는 다수 동시접속 실시간 전투보다 구성원이 개별 입장해 피해를 누적하는 방식을 권장한다.

### 17.2 원칙

- 길드 미가입자가 핵심 성장에서 완전히 배제되지 않게 한다.
- 길드 전용 필수 전투력 재화는 피한다.
- 길드 보상은 성장 보조, 꾸미기, 칭호 중심으로 설계한다.

---

## 18. 퀘스트와 무료 재화 공급

### 18.1 공급 비중 — 권장안

| 공급처 | 전체 무료 재화 비중 |
|---|---:|
| 일반 전투 | 55% |
| 일일 콘텐츠 | 20% |
| 일일·주간 퀘스트 | 20% |
| 이벤트·기타 | 5% |

### 18.2 퀘스트 보상 원칙 — 권장안

- 일일 퀘스트 전체 보상: 최고 해금 맵 1회 클리어 골드의 60~80%
- 주간 퀘스트 전체 보상: 최고 해금 맵 4~5회 클리어 가치
- gem은 일일 반복보다 주간·업적·이벤트 중심으로 지급한다.
- 퀘스트가 직접 전투보다 주요 수급처가 되지 않게 한다.

### 18.3 일일·주간 퀘스트 확정안

- 초기화 기준은 KST 00:00이다. 일일은 매일, 주간은 매주 월요일에 새 주기로 전환한다.
- 일일·주간은 각각 전투 참가, Wave 클리어, Monster 처치, 승리 4종으로 구성한다.
- 각 Quest 완료 시 활동도 25를 얻고, 활동도 25/50/75/100마다 누적 보상을 한 번씩 받는다.
- 개별 Quest 보상과 누적 보상은 모두 Excel Balance에서 조정한다.
- 현재 1차 기준 일일 총량은 Gold 7,000 + 왹져 DNA 10, 주간 총량은 Gold 50,000 + 왹져 DNA 100 + Gem 300이다.
- 진행도는 보상을 누른 시점이 아니라 서버가 승인한 production Settlement에서 반영한다.
- 주기가 바뀌면 이전 행을 삭제하지 않고 새 cycle key를 사용하며, 지난 주기의 미수령 보상은 이월하지 않는다.

### 18.4 영구 업적 확정안

- 업적은 일일·주간 Quest와 같은 Settlement 사실을 사용하지만 초기화 없이 계정 단위로 영구 누적한다.
- 1차 업적은 전투 참가, 승리, 완료 Wave, Monster Kill, Boss Kill, Support Kill의 단계형 업적과 해왕성~태양 행성별 최초 승리로 총 27종이다.
- 조건·목표치·단계·정렬·Gold·왹져 DNA·Gem 보상은 Excel `Achievement` 시트에서 관리하고 canonical `quest-balance.json`으로 변환한다.
- 진행도는 클라이언트 요청이 아니라 서버가 승인한 `PRODUCTION` Settlement에서만 증가한다. ABORTED 결과, 완전히 이탈한 참가자, Local/Validation Fixture는 영구 진행에 반영하지 않는다.
- 달성한 각 단계 보상은 사용자가 직접 받으며, 사용자·업적 및 requestId 기준으로 중복 지급을 차단한다.
- 여러 단계의 목표를 한 번에 넘긴 경우 달성한 각 단계는 독립적으로 수령할 수 있다.

---

## 19. 상점과 판매 가능 상품

### 19.1 판매 후보 — 권장안

- Mythic Gacha
- Alien 조각 로테이션
- 스킨
- 보드 테마
- 프로필·칭호·이모티콘
- Breeding 시간 단축
- 하트 충전
- 성장 세포·변이 촉매 주간 제한 상품
- 시즌 패스
- 닉네임 변경권

### 19.2 원칙

- 장비 시스템은 현재 범위에서 제외한다.
- gem으로 전투력을 무제한 구매하는 구조를 피한다.
- 성장 재료 상품은 일일·주간 구매 제한을 둔다.
- 꾸미기와 편의 상품 비중을 높인다.

### 19.3 상점 1차 확정 — 2026-09-19

- 1회 Gacha 300 gem, 10회 3,000 gem이며 매주 최초 3회는 2,700 gem.
- 골드·왹져DNA·성장세포 제한 상품, 등급별 일일 조각 상품, 계정별 20% 럭키 골드 특가 및 일 3회 보상형 광고 리롤을 구현한다.
- 정확한 가격·한도·리롤·영속 정책은 [상점 1차 정책](SHOP_POLICY.md)을 따른다.
- 실제 광고 미연결 운영 환경은 비활성화하며, 하트·현금 상품·스킨·패스는 별도 후속이다.

---

## 20. 재접속·이탈·관전

### 20.1 연결 종료 — 확정

- 일시적인 연결 종료만으로 `PLAYER_ABANDONED` 처리하지 않는다.
- 매치가 진행되는 동안 플레이어 세션, 보드, inGameGold 장부를 유지한다.
- 연결 종료 중에도 Monster 처치 골드를 계속 지급한다.
- 매치 종료 전에 재접속하면 모든 전투 상태를 복구한다.

### 20.2 최종 이탈 판정 — 확정

- 플레이어가 명시적으로 나가기를 선택한 경우
- 매치 종료 시점까지 복귀하지 않은 경우

위 조건에서만 최종 이탈로 판정한다.

### 20.3 재접속 세부값 — 미정

- UI에서 재접속 유예 시간을 표시할지 : X
- 오랜 연결 종료 후에도 매치 종료 전 복귀를 허용할지 : X
- 명시적 나가기 후 재입장을 완전히 금지할지 : 금지

기술적 연결 유지·재시도 타임아웃의 1차 권장값은 120초지만, 보상 자격 판정은 매치 종료 시점에 수행한다.

---

## 21. 매치 결과와 Settlement

### 21.1 Settlement 정의 — 확정

Settlement는 종료된 매치의 결과와 참가자 상태를 서버에서 확정하고, 영구 보상 계산 및 중복 지급 방지 기록으로 넘기는 정산 단계다.

Settlement는 최소 다음을 기록한다.

- requestId
- battleSessionId
- balanceVersion과 contentHash
- 최종 결과
- 최종 Wave
- 시작·종료 시간
- 참가자와 슬롯
- 탈락 여부와 탈락 Wave
- Kill, Support Kill, Boss Kill
- 초기·획득·소비·최종 inGameGold
- Monster 종류별 처치 수와 골드
- 요약 무결성 값

Unity의 런타임 전투 장부 `BattleSummary`와 서버 전송 DTO `BattleSettlementSummary`는 역할이 다르므로 분리한다.

- `BattleSummary`: Fusion 매치 중 Wave, Lane, Kill, Gold를 누적하는 내부 장부
- `BattleSettlementSummary`: 매치 종료 후 `POST /api/battle/settlements`로 보내는 공통 계약
- 최상위 필드: `requestId`, `battleSessionId`, `balanceVersion`, `contentHash`, `result`, `finalWave`, `startedAt`, `finishedAt`, `players`, `monsterKills`, `summaryHash`
- 참가자 필드: `playerId`, `playerSlot`, `eliminated`, `eliminatedWave`, `kills`, `supportKills`, `bossKills`, `initialInGameGold`, `inGameGoldEarned`, `inGameGoldSpent`, `finalInGameGold`
- Monster 필드: `monsterSpecId`, `totalKills`, `bossKills`, `totalKillGold`
- `eliminatedWave`는 탈락하지 않은 참가자에게 JSON `null`, 탈락한 참가자에게 양의 정수로 전송한다.
- `startedAt`, `finishedAt`은 Spring `LocalDateTime`이 읽을 수 있는 ISO-8601 local date-time 문자열이다.

### 21.2 결과 분류 — 권장 정리

- `CLEARED`: 80 Wave 정상 클리어
- `FAILED`: 정상 전멸 또는 Boss 시간 초과
- `PLAYER_ABANDONED`: 명시적 이탈 또는 매치 종료까지 미복귀
- `SERVER_ABORTED`: 서버·세션 장애로 정상 정산 불가

런타임 상태는 `MatchState`의 `CLEARED`, `FAILED`로 관리하고, Settlement 전송 결과는 서버 `BattleResult`와 동일한 `VICTORY`, `DEFEAT`, `ABORTED`를 사용한다. `PLAYER_ABANDONED`, `SERVER_ABORTED` 같은 세부 종료 원인은 별도 사유 필드가 추가되기 전까지 Settlement 결과값으로 직접 보내지 않는다.

### 21.3 협동 보상 자격 — 확정

- 한 플레이어가 탈락해도 관전을 유지하고 팀이 80 Wave를 클리어하면 두 플레이어에게 동일한 클리어 보상을 지급한다.
- 탈락한 플레이어가 명시적으로 나가면 해당 플레이어는 영구 보상을 받지 않는다.
- 두 플레이어가 매치 종료까지 남아 있다가 실패하면 최종 도달 Wave 기준 보상을 동일하게 받는다.
- 연결이 종료됐더라도 매치 종료 전에 복귀하면 정상 참가자로 처리한다.
- 매치 종료 시점까지 미복귀한 플레이어의 경우 연결불가의 상태를 120초 이상 유지하였을때만 영구 보상 지급 여부는 현재 정책상 미지급이다.
- `SERVER_ABORTED`는 하트를 반환하고 일반 클리어 보상은 지급하지 않는 방향을 권장한다.

### 21.4 실패 보상률 — 권장안

```text
도달 비율 = finalWave / 80
실패 보상률 = min(80%, 도달 비율 ^ 1.5)
```

- 10 Wave 미만은 보상하지 않는 것을 권장한다.
- 정상 클리어는 100%다.
- 정확한 최소 Wave와 곡선은 승인 전이다.

### 21.5 현재 임시 서버 보상 — 현행

현재 `game-reward.json`은 다음 임시값을 가진다.

- 기본 accountGold: 100
- Wave당 accountGold: 10
- 최대 accountGold: 1,000

행성별 보상과 실패 보상 정책이 확정되면 이 임시값을 대체해야 한다.

---

## 22. Photon Fusion 권한 정책

### 22.1 기본 원칙 — 확정

- 지속 전투 상태는 Fusion `[Networked]` 속성으로 관리한다.
- 일회성 요청은 RPC로 보낸다.
- State Authority가 최종 검증한다.
- 클라이언트는 결과를 직접 확정하지 않는다.

### 22.2 State Authority 검증 대상

- Kidnap 가능 여부와 비용
- 첫 빈칸 배치
- Merge 재료·종·등급
- Legendary 후보 생성·리롤·선택
- Mutation 활성화·재변이와 골드
- 인게임 강화
- 플레이어별 inGameGold
- Wave와 Boss Timer
- PlayerBattleState, PlayerConnectionState와 MatchState
- Kill·Support Kill·Boss Kill 장부
- Settlement 전송

### 22.3 Spring Boot 책임

- Authentication
- User와 영구 Wallet
- Alien 해금·조각·강화
- Gacha와 Shop
- Breeding
- Balance Version
- Battle Result와 Settlement
- Transaction Log

---

## 23. 데이터 파이프라인

### 23.1 목표 구조 — 확정

```text
Excel/CSV
→ Validation
→ Common JSON
├→ Unity Importer → ScriptableObject
└→ Spring Loader → DB/Cache
```

핵심 데이터:

- Alien
- Skill
- Mutation
- Mutation Injector
- Monster
- Wave
- Economy
- Field Limit
- Merge Rule
- Mythic Choice
- Gacha
- Breeding
- Reward
- Balance Manifest

### 23.2 운영 원칙

- Unity와 Spring이 같은 Balance Version과 contentHash를 사용한다.
- 매치 시작 시 Balance Version을 고정한다.
- Settlement에서 매치 시작 버전과 서버 버전을 검증한다.
- 하드코딩된 Wave·비용·보상 수치는 단계적으로 Balance 데이터로 이동한다.

---

## 24. 도메인 소유권

### 24.1 User/System

- Lobby, Shop, Collection
- Economy, Alien, Skill
- Kidnap, Merge, Mutation, Mutation Injector
- StatCalculator와 데이터 파이프라인
- Spring Boot 전체
- Fusion 경제·시스템 로직
- Settlement 서버 처리와 영구 보상

### 24.2 Battle

- Battle Map, Scene, Prefab
- Monster, Boss, Wave
- Projectile, Physics, Collision
- Target Search
- Animation, Effect
- Shared Lane, Waypoint
- NetworkTransform
- Hit 적용
- Fusion 전투 실행과 Settlement 전투 장부 생성

### 24.3 Shared

- DTO, Enum, Interface
- DamagePayload, IDamageable, ITargetProvider, HitEvent
- PlayerBattleState, PlayerConnectionState, MatchState
- GridPosition
- Network Contract
- Settlement 요청 계약

Shared 계약 변경 시 양쪽 담당자에게 알리고 양쪽 컴파일을 확인한다.

---

## 25. 현재 구현 상태 요약

| 영역 | 상태 | 비고 |
|---|---|---|
| 4x6 보드·24칸 | 구현 | 서버와 Unity 기반 존재 |
| Kidnap 99.5/0.5 | 구현 | 비용 선형 증가 구현 |
| 동일 종·동일 등급 Merge | 구현 | 다음 등급 랜덤 구현 |
| DNA 계승 | 구현 | A/B 50% 포함 |
| Legendary 후보 3종·리롤 | 부분 구현 | Fusion은 해금 수와 무관하게 전투용 풀에서 3종 선택, 레거시 Java는 단일 즉시 추첨 |
| 계승 DNA와 변이 | 부분 구현 | 미해금 Mythic만 DNA 봉인. 2기기 확인 및 사람 인수 대기 |
| Gacha 18종 | 서버·Unity 기반 | 멱등 구매와 UI 존재 |
| Breeding 20종 | 서버 기반 | Unity UI 연결 필요 |
| Alien 영구 강화 | 서버·Unity 기반 | 최종 비용·성장 곡선 재조정 필요 |
| DamagePayload/IDamageable | 부분 구현 | ITargetProvider/HitEvent 미구현 |
| Wave/Boss/Lane | 로컬 기반 | Balance 연결과 Fusion 전환 필요 |
| Photon Fusion 게임 상태 | 미구현에 가까움 | SDK는 있으나 자체 Networked/RPC 부족 |
| Player 탈락·관전 | 미구현 | 상태·UI·스폰 중단 필요 |
| Settlement 서버 기반 | 구현 중 | 저장 계약 존재, Battle 전송·보상 연결 필요 |
| 행성 스테이지 | 기획 | 맵·기믹·보상 확정 필요 |
| 일일 콘텐츠 | 서버 구현 | Stage·보상·KST 입장 장부 완료, 실제 Battle 연결 필요 |
| 무한 랭킹 | 기획 | 시즌·검증·보상 필요 |
| 길드 | 기획 | MVP 이후 권장 |

---

## 26. 구현 우선순위

Codex에 전달할 수 있는 담당자별 세부 Task, 선행 관계, 현재 상태는 `docs/98_IMPLEMENTATION_TASKS.md`를 기준으로 관리한다.

### P0 — 2인 매치 성립

1. Fusion 2인 Battle Session
2. PlayerBattleState, PlayerConnectionState와 MatchState
3. Networked Wave, Monster, Boss, TickTimer
4. State Authority 기반 Kidnap·Merge·Gold
5. Legendary 후보 선택·리롤 Network Contract
6. 재접속과 세션 복구
7. Battle Settlement 장부와 서버 전송

### P1 — 핵심 성장과 전투 완성

1. Mutation 활성화·재변이
2. Mutation StatCalculator
3. Damage Shared Contract 완성
4. 영구 강화 밸런스
5. 인게임 강화
6. 행성별 Monster·Boss 밸런스
7. Settlement 보상 지급과 Transaction Log

### P2 — 콘텐츠 확장

1. 행성 스테이지
2. 일일 콘텐츠
3. 무한 Wave 랭킹
4. Quest와 Achievement
5. Shop 편의·꾸미기 상품
6. Breeding Unity UI

### P3 — 소셜·장기 운영

1. Guild
2. Guild Boss
3. 시즌 랭킹
4. 시즌 패스
5. 이벤트 콘텐츠

---

## 27. 최종 확정이 필요한 정책

1. 일반 매치 목표 시간
2. Wave별 최종 Spawn 수와 간격
3. Legendary 리롤 비용과 후보 재등장 규칙
4. 신규 사용자의 기본 Mythic 해금 수
5. 꽝형 2개 보상 상세
6. 행성별 권장 전투력과 보상
7. 영구 강화 비용·조각·성장 세포 요구량
8. 실패 보상 최소 Wave와 보상 곡선
9. Quest별 구체 보상
10. 일일 콘텐츠 입장·보상·초기화 시각
11. 무한 모드 시즌 길이와 구간 보상
12. Guild 콘텐츠 출시 단계
13. Breeding 전용 Mythic 확률과 천장
14. 연결 종료·명시적 이탈·매치 종료 시 보상 경계
15. 상점 성장 상품의 구매 제한
### 21.6 80 Wave 행성 보상 정책 — 확정

- 일반 협동 매치는 행성별 80 Wave이며, 보상 기준은 현재 진행 중인 Wave가 아니라 완전히 클리어한 마지막 Wave다.
- `highestClearedWave`는 마지막으로 완전히 클리어한 Wave, `failedAtWave`는 실패가 발생한 Wave다.
- Wave 70 진행 중 실패하면 69 보상까지만 지급한다. Wave 70을 클리어한 뒤 Wave 71에서 실패하면 70 보상을 지급한다.
- 행성별 10·20·30·40·50·60·70·80 체크포인트 보상은 각 행성에서 최초 1회만 지급한다.
- 체크포인트 보상은 Gold와 기존 `universalPiece`(대체 코인)로 구성한다.
- 최초 80 Wave 클리어 젬은 해왕성 3,000부터 태양 11,000까지 행성 순서에 따라 1,000씩 증가한다.
- 같은 행성을 다시 클리어하면 최초 체크포인트·최초 클리어 젬은 지급하지 않고 반복 승리 Gold만 지급한다.
- 관전자와 탈락자는 매치 종료까지 남아 있으면 보상 대상이다. 명시적 이탈 또는 120초 이상 미복귀한 플레이어는 영구 보상 대상에서 제외한다.
- 태양은 콘텐츠 잠금이 아니라 극고난도 최종 행성으로 운영한다. 캠페인 전체 완료 보상은 후속 정책으로 보류한다.
