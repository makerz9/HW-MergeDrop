# 구조정리 - 지형

- 바구니 형태에서 행성 원형 방식으로 변경됨.
- 행성(모행성): 둥근 지형. 블럭이 쌓이는 바닥(운석 생물의 둥지) 역할을 한다. 화면 중앙에 1개. 그림은 `planetplanet.png`(씬에서 지정)에 외곽선을 두른다. (행성이 3개까지 늘어나는 계획은 보류, 아래 "행성 여러 개")
- 드롭 궤도: 행성마다 바깥을 두르는 원. 블럭을 떨어뜨리는 위치이자, 블럭이 너무 높이 쌓였는지 판단하는 기준선.

## 값

| 항목 | 값 | 코드 위치 |
| --- | --- | --- |
| 행성 반지름 | 3.5 (중심 0, 0). 블럭이 생각보다 높이 안 쌓여서 2.5에서 +1 | `MergeDropSceneBuilder.PlanetRadius` |
| 드롭 궤도 반지름 | 6.5 | `MergeDropSceneBuilder.DropOrbitRadius` → `Planet.orbitRadius` |
| 행성 자리 | (0, 0), (15, 0), (-15, 0) | `MergeDropSceneBuilder.PlanetSlots` → `MergeGame.planetSlots` |
| 카메라 크기 | 직교 크기 7.5 (궤도 반지름 + 여백 1) | `MergeDropSceneBuilder.CameraMargin` |

- 씬은 `MergeDrop > Build Scene` 메뉴(`Editor/MergeDropSceneBuilder.cs`)로 만든다. 값을 바꿀 땐 빌더 상수를 고치고 씬을 다시 만든다.
- 드롭 위치에서 행성 표면까지 희미한 가이드 선이 보인다.
- 행성 체력이 줄면 행성에 금이 간다(기준은 [시스템](system.md) 참고, 모양은 아래 "행성 금").

## 행성 여러 개 (보류: #94 구조만 있음, #96·#99 보류)

지금 게임은 모행성 하나로 진행한다. 아래는 코드 구조(#94)와 보류된 계획이다.


- 10단계 블럭이 태어나면 그 블럭이 비어 있는 행성 자리로 옮겨 가 새 행성이 된다([블럭](block.md) 참고). 행성은 최대 3개.
- 행성 자리는 미리 정해 둔 3곳이다: 첫 행성 (0, 0), 두 번째 오른쪽 (15, 0), 세 번째 왼쪽 (-15, 0). 중심 사이 15 > 궤도 지름 13이라 궤도끼리 2 유닛 떨어진다. 가로로 늘어놓아 16:9 화면에서 줌아웃이 덜 된다.
- 새 행성은 블럭이 없는 빈 상태로 시작하고, 반지름·궤도·체력은 첫 행성과 같다.
- 각 행성은 자기 드롭 궤도, 체력, 금을 따로 가진다.
- 드롭: 다음 블럭은 마우스에서 가장 가까운 행성의 궤도 위에 나오고, 그 행성 중심 쪽으로 떨어진다. 블럭은 떨어진 행성의 중력만 받는다.
- 구현(#94): 행성 하나 = `Planet` 컴포넌트(행성 오브젝트에 붙음). 체력, 중력(`PlanetGravity`), 드롭 궤도(별도 `DropOrbit` 오브젝트를 참조), 금(`PlanetCracks`), 블럭 목록을 각자 가진다. `MergeGame`은 행성 목록(`planets`)과 자리(`planetSlots`)를 갖고 체력·궤도 걸침(금단 벌칙, #159)을 행성별로 판정한다. 블럭(`Piece`)은 자기 행성(`Piece.Planet`)의 중력만 받는다. 지금은 첫 행성 하나만 만들고, 드롭·적 목표·HUD 체력은 첫 행성 기준이다.
- 카메라: 행성이 늘면 모든 행성의 가운데를 중심으로 모든 궤도가 보이도록 줌아웃한다. 적 스폰 범위도 같이 넓어진다([적](enemy.md) 참고).

## 드롭 궤도 모양

- 연한 빨강 점선 원.
- 천천히 회전한다.
- 블럭이 걸쳐 있는 동안은 붉게 깜박여 경고한다.

| 항목 | 값 | 코드 위치 |
| --- | --- | --- |
| 색 | 연한 분홍빛 빨강 `#FF5C8A` 알파 50%, 걸침 경고 땐 `#FF3B3B` 깜박임 | `MergeDropSceneBuilder.OrbitColor`, `MergeGame.orbitDangerColor` |
| 점선 | 72칸, 선 두께 약 0.06 유닛 (`OrbitDashedRing.png`) | `MergeDropSceneBuilder.OrbitDashCount` |
| 회전 속도 | 초당 6도 (1분에 한 바퀴), 게임오버 때는 시간 배율을 따라 느려지다 멈춤 | `OrbitSpin.degreesPerSecond` |

## 행성 금 (#75)

- 행성 가장자리에서 중심 쪽으로 뻗는 어두운 지그재그 선. 중간에 짧은 잔금이 하나 갈라진다.
- 금이 하나씩 쌓인다. 금끼리 겹치지 않게 대략 90도씩 떨어진 곳에 생기고, 판마다 위치가 달라진다.
- 금이 갈 때: 금이 0.18초 동안 가장자리에서 안쪽으로 뻗어 나가고, 행성이 0.3초 동안 흔들리며 잠깐 밝아진다.
- 재시작(R)하면 금이 모두 사라지고 깨끗한 행성으로 돌아온다.

| 항목 | 값 | 코드 위치 |
| --- | --- | --- |
| 금 색 | 어두운 남색 (0.08, 0.14, 0.24), 씬에서 지정 | `PlanetCracks.crackColor` |
| 금 길이 | 행성 반지름 × 0.45~0.7 | `PlanetCracks.lengthRange` |
| 꺾인 마디 | 5마디, 마디마다 최대 28도 | `PlanetCracks.segmentCount`, `zigzagAngle` |
| 선 두께 | 가장자리 0.11 → 안쪽 0.035 유닛 | `PlanetCracks.thickness` |
| 뻗는 시간 | 0.18초 | `PlanetCracks.growDuration` |
| 흔들림 | 0.3초, 최대 0.08 유닛(점점 줄어듦), 밝기 +35% | `PlanetCracks.shakeDuration`, `shakeAmplitude`, `flashAmount` |

- 구현: 행성(`Planet`)에 붙은 `PlanetCracks`. 금은 실행 중 만든 흰 사각형 조각을 이어 그려 에셋이 따로 없다. `Planet.Damage`(`MergeGame.DamagePlanet`이 부름)가 체력이 바뀔 때 `OnHealthChanged`를, `Planet.ResetPlanet`(재시작)이 `ResetCracks`를 부른다.
