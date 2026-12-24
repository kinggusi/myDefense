# 해왕성 전투판 A안 · 미드나이트

2026-12-22 · `feature/battle-roster-directions` · 기준 커밋 `a597979`

해왕성의 실제 전투판에 A안만 적용했다. 무광 남색 프레임, 청록색 짧은 조명과 양쪽 중앙의 작은 마름모를 유지했다. 프레임에는 오로라 장식을 추가하지 않았다. 해왕성과 하늘은 기존 배경을 그대로 사용한다.

| Host · W079 | Client · W079 |
| --- | --- |
| ![Host의 해왕성 전투 화면](battle-neptune-midnight/host-w079.png) | ![Client의 해왕성 전투 화면](battle-neptune-midnight/client-w079.png) |

## 적용 범위

- [NEPTUNE_Terrain.png](../../Client/Assets/Art/Battle/Planets/SFDetailBattlefields/NEPTUNE_Terrain.png)에는 테두리와 바닥만 들어 있다. 타일, 포털, 유닛과 몬스터는 실행 중에 표시된다. 기존 텍스처 경로와 메타를 유지했다.
- [BattleBoardSurface.shader](../../Client/Assets/Scripts/Battle/Presentation/BattleBoardSurface.shader)에서 지형의 알파와 기존 가장자리 페이드를 함께 사용한다. 투명 모서리 뒤로 해당 행성의 하늘이 보인다. 나머지 8개 상세 지형은 RGB여서 기존 혼합 비율을 유지한다.
- [PlanetBattlefieldTests.cs](../../Client/Assets/Editor/Tests/PlanetBattlefieldTests.cs)에 해왕성 원본의 알파 채널, 투명 여백과 불투명 난간·바닥을 확인하는 렌더링 검사를 추가했다. 그래픽 장치가 필요한 검사다.

보드 좌표, 카메라, 이동 경로, 충돌체, 포털 로직과 다른 행성의 원화는 변경하지 않았다.

## 검증

Unity 6000.3.4f1 · Windows · Direct3D 11 · 별도 검증 사본 사용

| 항목 | 결과 |
| --- | --- |
| EditMode 선별 검사 | 140개 통과, 실패 0, 건너뜀 0. 최초 122개와 행성 목록·적용·세션 검사 18개를 함께 실행한 결과다. |
| Development 빌드 | 성공. 검증용 유닛 배치와 자동 시작 코드는 별도 사본에서만 사용했다. |
| 실제 전투 | 개발용 Fusion 세션 `P1VAL-NEPTUNE-W079-f82884626485`에서 한 PC의 두 창을 390×844로 실행했다. 게임 오디오는 검증 프로세스에서만 음소거했다. |
| 양쪽 동기화 | 각 보드에 유닛 20종과 빈칸 4개를 준비했다. 두 창 모두 40종의 ID·등급 일치와 W079 클리어를 기록했다. 종료 시 양쪽 잔여 몬스터는 0마리였다. |
| 화면 | 대기와 전투 캡처에서 좌우 여백은 약 10~11px이다. 네 모서리와 양쪽 조명이 모두 보이고 상하 포털과 중앙 통로가 프레임에 가려지지 않았다. |

휴대폰 실기와 사용자의 최종 외형 확인은 남아 있다. 이번 검증은 한 PC에서 두 프로세스로 진행했다.

<details>
<summary>원화 제작 기록과 최종 프롬프트</summary>

내장 이미지 생성 도구에 `A_미드나이트.png`만 참조 이미지로 전달했다. 배경 투명 옵션을 사용했다.

```text
Edit the reference into ONE isolated usable 2D game floor asset. Retain ONLY the dark midnight-blue beveled perimeter chassis of this exact reference, with a SINGLE flat solid opaque deep navy matte blank floor plate filling the ENTIRE inside of the frame from wall to wall. Exterior beyond the chassis TRANSPARENT (alpha). Remove the entire sky, planet and aurora. Inside remove EVERYTHING including all characters, both portals, grids, tiles, inset game boards, borders of the two inset boards, center divider, internal panel lines, interior shapes, decorations, sparks and UI. Replace all the inside with a completely clean, quiet continuous opaque flat midnight blue floor (#1a2841) all the way to the inside of the rim, very subtle contact shadow only along that rim. NOT a hole in the center. No text or symbols.
Preserve the exact outer shape, balanced silhouette and styling of the slim satin matte dark navy chamfered octagonal chassis from the input. Thin ice-blue edge highlights, elongated simple flat panels, two small cyan dash lights on each side rail, a tiny cyan diamond in the middle of each side where the halves meet, one short cyan dash at the center of the top and bottom rails. Keep the number and placement of lights fixed. No ornament or new parts. Razor-clean high resolution premium 2.5D mobile game art. Straight-on orthographic aligned axes, no perspective. Portrait 3:4. Center the plate, full silhouette visible including cut corners, equal transparent margin of around 4 percent at left and right, 6 percent above and below. Frame wall thickness only 5-6 percent of the image width, preserve a very large solid flat navy center. No cast shadow outside chassis.
```
</details>
