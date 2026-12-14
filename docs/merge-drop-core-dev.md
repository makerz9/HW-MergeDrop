# 머지 드롭 코어 개발 문서 (이슈 #1)

## 개요

* 원형 조각을 떨어뜨려 같은 단계끼리 합치는 머지 드롭 퍼즐의 **한 판 루프**를 구현
* 흐름: 시작 → 드롭 → 머지 → 점수 → 게임오버 → R 재시작
* 환경: Unity 6000.7.0f1, URP 2D, Input System, Rigidbody2D·CircleCollider2D

## 범위

* **포함**: 마우스 드롭·다음 조각 미리보기, 같은 단계 머지, 점수 표시, 경계선 게임오버, R 재시작, 단계 데이터 한곳 관리
* **제외**: 아트, 사운드, 타이틀 화면 (그래픽은 원·사각형과 색만)

## 설계

### 변경 파일 한눈에 보기

| 구분 | 파일 | 역할 |
| --- | --- | --- |
| 🟢 추가 | `PieceTierTable.cs` | 단계 데이터 |
| 🟢 추가 | `Piece.cs` | 조각 하나 |
| 🟢 추가 | `MergeGame.cs` | 게임 진행 관리 |
| 🟢 추가 | `DropController.cs` | 마우스 입력·드롭 |
| 🟢 추가 | `GameHud.cs` | 점수·게임오버 UI |
| 🟢 추가 | `Editor/MergeDropSceneBuilder.cs` | 씬·에셋 생성 메뉴 |
| 🟡 수정 | `Assets/Scenes/SampleScene.unity` | 빌더로 다시 구성 |
| 🔴 삭제 | `Test.cs` | 빈 템플릿 |

> 스크립트 위치: `Assets/01.Script/`

---

### 1. 데이터 — `PieceTierTable.cs`

* `Tier { radius, color, score }` 배열 (11단계)
* `dropTierCount = 5` → 0~4단계 중 무작위 드롭
* `Reset()` → 기본값 채우기

### 2. 조각 — `Piece.cs`

* `Setup()` → 단계별 크기·색 적용
* `Hold()` / `Drop()` → 물리 끄기 / 켜기
* `TryMerge()` → 같은 단계와 닿으면 머지 요청
  * 두 조각이 모두 충돌 콜백을 받으므로 `Serial`이 작은 쪽만 요청

### 3. 게임 진행 — `MergeGame.cs`

* `SpawnPiece()` → 조각 생성
* `RequestMerge()` → 두 점의 중간에 한 단계 위 조각 생성 + 점수 추가
* `UpdateGameOverCheck()` → 경계선 판정
* `Restart()` → 조각·점수·상태 초기화
* `Update()` → 게임오버 중 R 키 입력 처리

### 4. 입력·드롭 — `DropController.cs`

* `Update()` → `Mouse.current`로 위치 이동·클릭
* `MoveTo()` → 드롭 위치를 벽 안쪽으로 제한
* `DropHeld()` → 드롭 후 0.5초 쿨다운
* `TakeNext()` / `CreatePreview()` → 다음 조각 집기 / 미리보기

### 5. UI — `GameHud.cs`

* `SetScore()` → 점수 표시
* `SetGameOver()` → 게임오버 패널 표시

### 6. 에디터 도구 — `Editor/MergeDropSceneBuilder.cs`

* 메뉴 `MergeDrop/Build Scene` 하나로 아래를 모두 생성
  * `02.Art/` → `Circle.png`, `Square.png`
  * `03.Data/` → `PieceTierTable.asset`, `Piece.physicsMaterial2D`
  * `04.Prefab/` → `Piece.prefab`
  * `SampleScene` → 카메라, 통, 경계선, `Game`, `HUD`

---

### 주요 규칙 값

| 항목 | 값 |
| --- | --- |
| 드롭 직후 판정 제외 | 1초 |
| 경계선 위 유지 → 게임오버 | 2초 |
| 다음 조각까지 대기 | 0.5초 |
| 머지 안 되는 단계 | 10 (최고) |
| 얻는 점수 | 새로 만들어진 단계의 `score` |

## 의의

* 단계 데이터를 에셋 한곳에 모아 **코드 수정 없이 밸런스 조정** 가능
* 씬·프리팹을 텍스트로 직접 수정하지 않고 **에디터 메뉴로 재생성** 가능
* 씬을 다시 불러오지 않는 재시작으로 **빌드 설정에 의존하지 않음**
* 플레이 모드에서 드롭·머지·최고 단계·게임오버(3.03초)·R 재시작을 **실제 Input System 이벤트로 검증**

## 아쉬운점

* 사람이 직접 조작하는 감각은 확인하지 못함 (테스트 중 실제 커서가 주입한 마우스 위치를 덮어씀)
* 긴 플레이의 밸런스와 연쇄 머지 체감은 검증하지 않음
* HUD 배치는 1280×720에서만 확인
* 내장 폰트에 한글이 없어 화면 문구가 영문
* 머지 팝 연출이 스케일을 바꿔 순간적으로 콜라이더 크기도 함께 변함

## 개선 및 수정 방안

* 직접 플레이 테스트 후 `PieceTierTable` 반지름·점수, 유예·제한 시간 조정
* 한글 TextMeshPro 폰트 에셋 도입 후 문구 한글화
* 팝 연출을 자식 스프라이트에만 적용해 물리와 분리
* 해상도별 HUD 앵커 점검, 최고 점수 저장, 효과음·파티클 추가 (다음 이슈)
* 머지·게임오버 규칙을 PlayMode 테스트로 고정해 회귀 방지
