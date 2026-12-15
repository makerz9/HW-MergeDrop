# 구조

## 스크립트 (`Assets/01.Script/`)

| 파일 | 역할 |
| --- | --- |
| `PieceTierTable.cs` | 단계별 반지름·색·점수와 드롭 후보 수를 한곳에 모은 ScriptableObject |
| `Piece.cs` | 조각 하나. Rigidbody2D + CircleCollider2D + SpriteRenderer. 같은 단계와 닿으면 머지 요청 |
| `MergeGame.cs` | 한 판의 상태: 조각 생성, 머지, 점수, 게임오버 판정, R 재시작 |
| `DropController.cs` | 마우스로 드롭 위치 이동·클릭 드롭, 다음 조각 미리보기 |
| `PathTerrain.cs` | 길 모양 지형. 웨이포인트로 길 바닥과 양옆 벽(충돌)을 만든다 → [path-terrain.md](path-terrain.md) |
| `GameHud.cs` | uGUI Text로 점수와 게임오버 패널 표시 |
| `Editor/MergeDropSceneBuilder.cs` | 씬과 에셋을 만드는 에디터 메뉴 |

## 머지 처리

1. 두 조각 모두 `OnCollisionEnter2D/Stay2D`를 받으므로, 생성 번호(`Serial`)가 작은 쪽만 `MergeGame.RequestMerge`를 호출한다.
2. `RequestMerge`는 두 조각에 `IsMerging`을 표시한 뒤 제거하고, 중간 지점에 한 단계 위 조각을 만든다. 같은 프레임에 다른 조각과의 머지가 겹쳐도 이 표시 때문에 한 번만 처리된다.
3. 최고 단계, 아직 들고 있는 조각(`IsDropped == false`), 게임오버 상태에서는 머지하지 않는다.
4. 새 조각은 0.12초 동안 70% → 100% 크기로 커지는 팝 연출을 한다.

## 게임오버 판정

`MergeGame.Update`에서 매 프레임 떨어뜨린 지 1초가 지난 조각 중 `y + 반지름`이 경계선보다 높은 것이 있는지 본다. 있으면 타이머가 늘고, 없으면 0으로 돌아간다. 2초가 되면 게임오버.

## 재시작

씬을 다시 불러오지 않고 `MergeGame.Restart()`가 조각을 모두 지우고 점수와 상태를 초기화한 뒤 `DropController.ResetDrop()`으로 새 조각을 집는다. 그래서 빌드 설정의 씬 목록에 의존하지 않는다.

## 씬과 에셋 만들기

씬·프리팹 파일을 직접 편집하지 않고 메뉴 **MergeDrop › Build Scene**으로 만든다. 다시 실행하면 같은 구성으로 덮어쓴다(단, `PieceTierTable.asset`은 있으면 값을 유지).

생성되는 것:

- `Assets/02.Art/Circle.png`, `Square.png`: 흰색 도형 스프라이트(1유닛)
- `Assets/03.Data/PieceTierTable.asset`, `Piece.physicsMaterial2D`(마찰 0.3, 탄성 0.05)
- `Assets/04.Prefab/Piece.prefab`: Rigidbody2D(Continuous, Interpolate, 중력 1.5) + CircleCollider2D(반지름 0.5)
- `Assets/Scenes/SampleScene.unity`: 카메라(orthographic 7), 길 모양 지형(`Terrain`, 조각 이동 범위 x ±10.75), 경계선(y=3.4), 드롭 가이드, NEXT 위치, `Game`, `HUD`

HUD 글꼴은 내장 `LegacyRuntime.ttf`이고 한글 글리프가 없으므로 화면 문구는 영문이다.
