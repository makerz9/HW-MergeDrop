# 구조정리 - 지형

- 바구니 형태에서 행성 원형 방식으로 변경됨.
- 행성: 화면 중앙의 둥근 지형. 블럭이 쌓이는 바닥 역할을 한다.
- 드롭 궤도: 행성 바깥을 두르는 원. 블럭을 떨어뜨리는 위치이자, 블럭이 너무 높이 쌓였는지 판단하는 기준선.

## 값

| 항목 | 값 | 코드 위치 |
| --- | --- | --- |
| 행성 반지름 | 2.5 (중심 0, 0) | `MergeDropSceneBuilder.PlanetRadius` |
| 드롭 궤도 반지름 | 6.5 | `MergeDropSceneBuilder.DropOrbitRadius` → `DropController.orbitRadius` |
| 카메라 크기 | 직교 크기 7.5 (궤도 반지름 + 여백 1) | `MergeDropSceneBuilder.CameraMargin` |

- 씬은 `MergeDrop > Build Scene` 메뉴(`Editor/MergeDropSceneBuilder.cs`)로 만든다. 값을 바꿀 땐 빌더 상수를 고치고 씬을 다시 만든다.
- 드롭 위치에서 행성 표면까지 희미한 가이드 선이 보인다.
