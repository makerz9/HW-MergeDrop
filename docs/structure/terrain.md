# 구조정리 - 지형

- 바구니 형태에서 행성 원형 방식으로 변경됨.
- 행성: 화면 중앙의 둥근 지형. 블럭이 쌓이는 바닥 역할을 한다.
- 드롭 궤도: 행성 바깥을 두르는 원. 블럭을 떨어뜨리는 위치이자, 블럭이 너무 높이 쌓였는지 판단하는 기준선.

## 값

| 항목 | 값 | 코드 위치 |
| --- | --- | --- |
| 행성 반지름 | 3.5 (중심 0, 0). 블럭이 생각보다 높이 안 쌓여서 2.5에서 +1 | `MergeDropSceneBuilder.PlanetRadius` |
| 드롭 궤도 반지름 | 6.5 | `MergeDropSceneBuilder.DropOrbitRadius` → `DropController.orbitRadius` |
| 카메라 크기 | 직교 크기 7.5 (궤도 반지름 + 여백 1) | `MergeDropSceneBuilder.CameraMargin` |

- 씬은 `MergeDrop > Build Scene` 메뉴(`Editor/MergeDropSceneBuilder.cs`)로 만든다. 값을 바꿀 땐 빌더 상수를 고치고 씬을 다시 만든다.
- 드롭 위치에서 행성 표면까지 희미한 가이드 선이 보인다.
- 행성 체력이 줄면 행성에 금이 간다(기준은 [시스템](system.md) 참고).

## 드롭 궤도 모양

- 연한 빨강 점선 원.
- 천천히 회전한다.
- 블럭이 걸쳐 있는 동안은 붉게 깜박여 경고한다.

| 항목 | 값 | 코드 위치 |
| --- | --- | --- |
| 색 | 연한 빨강 (1, 0.55, 0.55, 알파 0.45) | `MergeDropSceneBuilder.OrbitColor` |
| 점선 | 72칸, 선 두께 약 0.06 유닛 (`OrbitDashedRing.png`) | `MergeDropSceneBuilder.OrbitDashCount` |
| 회전 속도 | 초당 6도 (1분에 한 바퀴), 게임오버 때는 시간 배율을 따라 느려지다 멈춤 | `OrbitSpin.degreesPerSecond` |
