# 구조

## 스크립트 (`Assets/01.Script/`)

| 파일 | 역할 |
| --- | --- |
| `PieceTierTable.cs` | 단계별 반지름·색·점수·변 수·스프라이트와 드롭 후보 수를 한곳에 모은 ScriptableObject |
| `Piece.cs` | 조각 하나. Rigidbody2D + PolygonCollider2D + SpriteRenderer. 같은 단계와 닿으면 머지 요청 |
| `MergeGame.cs` | 한 판의 상태: 조각 생성, 머지, 점수·최고 점수, 단계별 개수, 게임오버 연출, R 재시작 |
| `MergeBurst.cs` | 머지 순간 파편이 터지는 표시용 이펙트 (물리 없음, 끝나면 스스로 삭제) |
| `DropController.cs` | 마우스로 드롭 위치 이동·클릭 드롭, 다음 조각 미리보기 |
| `PathTerrain.cs` | 길 모양 지형. 웨이포인트로 길 바닥과 양옆 벽(충돌)을 만든다 → [path-terrain.md](path-terrain.md) |
| `Enemy.cs` | 길을 따라 A→B로 움직이는 네모 적. 체력·체력바, 물리 없음 → [enemy-and-attack.md](enemy-and-attack.md) |
| `EnemySpawner.cs` | 3초마다 입구 A에서 적 생성. 재시작 때 적·투사체 정리 |
| `PieceAttack.cs` | 떨어뜨린 조각이 사거리 안 가장 가까운 적에게 투사체 발사 (공격력 = 변 개수) |
| `Projectile.cs` | 조각을 줄인 모양의 투사체. 대상 추적, 닿으면 데미지 |
| `GameHud.cs` | uGUI로 점수·최고 점수, 단계별 개수 패널, 게임오버 팝업 연출 표시 |
| `Editor/MergeDropSceneBuilder.cs` | 씬과 에셋을 만드는 에디터 메뉴 |

## 머지 처리

1. 두 조각 모두 `OnCollisionEnter2D/Stay2D`를 받으므로, 생성 번호(`Serial`)가 작은 쪽만 `MergeGame.RequestMerge`를 호출한다.
2. `RequestMerge`는 두 조각에 `IsMerging`을 표시한 뒤 제거하고, 중간 지점에 한 단계 위 조각을 만든다. 같은 프레임에 다른 조각과의 머지가 겹쳐도 이 표시 때문에 한 번만 처리된다.
3. 최고 단계, 아직 들고 있는 조각(`IsDropped == false`), 게임오버 상태에서는 머지하지 않는다.
4. 새 조각은 0.12초 동안 70% → 100% 크기로 커지는 팝 연출을 하고, `MergeBurst.Spawn()`이 결과 도형 모양의 밝은 파편 8개를 가장자리에서 퍼뜨린다(0.4초).

## 도형

`Piece.Setup()`이 단계의 `sprite`를 적용하고, `Piece.RegularPolygon(sides, 0.5)`로 콜라이더 꼭짓점을 정한다(첫 꼭짓점이 위). 스프라이트와 콜라이더 모두 외접원 지름 1유닛 기준이고, 크기는 스케일(반지름 × 2)로 맞춘다.

## 게임오버 판정

`MergeGame.Update`에서 매 프레임 떨어뜨린 지 1초가 지난 조각 중 `y + 반지름`이 경계선보다 높은 것이 있는지 본다. 있으면 타이머가 늘고, 없으면 0으로 돌아간다. 2초가 되면 `GameOverSequence()`가 시작된다.

1. `IsGameOver = true`로 드롭·머지를 막는다.
2. 실제 시간 1초 동안 `Time.timeScale`을 1 → 0.1로 줄이고, `fixedDeltaTime`도 같은 비율로 줄여 물리가 부드럽게 느려지게 한다.
3. 물리를 멈추고 시간을 원래대로 돌린 뒤 최고 점수를 저장하고 `GameHud.PlayGameOver()`를 호출한다.
4. `GameHud`는 unscaled time으로 패널 페이드 → SCORE 슬라이드 → BEST 슬라이드 → 안내 문구 순서로 보여 준다. R은 `CanRestart`가 켜진 뒤(팝업 이후)에만 받는다.

## 재시작

씬을 다시 불러오지 않고 `MergeGame.Restart()`가 시간 배율을 되돌리고, 조각을 모두 지우고 점수와 상태를 초기화한 뒤 `DropController.ResetDrop()`으로 새 조각을 집는다. 그래서 빌드 설정의 씬 목록에 의존하지 않는다.

## 씬과 에셋 만들기

씬·프리팹 파일을 직접 편집하지 않고 메뉴 **MergeDrop › Build Scene**으로 만든다. 다시 실행하면 같은 구성으로 덮어쓴다(단, `PieceTierTable.asset`은 있으면 값을 유지).

생성되는 것:

- `Assets/02.Art/Poly3.png` ~ `Poly13.png`: 흰색 정다각형 스프라이트(256px, 1유닛), `Square.png`: 벽·선용 사각형. 테이블의 `sides`·`sprite`가 비어 있으면 채운다.
- `Assets/03.Data/PieceTierTable.asset`, `Piece.physicsMaterial2D`(마찰 0.3, 탄성 0.05)
- `Assets/04.Prefab/Piece.prefab`: Rigidbody2D(Continuous, Interpolate, 중력 1.5) + PolygonCollider2D
- `Assets/Scenes/SampleScene.unity`: 카메라(orthographic 7), 길 모양 지형(`Terrain`, 조각 이동 범위 x ±9.1 중 가운데 ±2.9 제외, 양끝 입구 뚜껑), 경계선(y=3.4), 드롭 가이드, NEXT 위치, `Game`, `EnemySpawner`, `HUD`(SCORE·BEST, 개수 패널, 게임오버 팝업)

HUD 글꼴은 내장 `LegacyRuntime.ttf`이고 한글 글리프가 없으므로 화면 문구는 영문이다.
