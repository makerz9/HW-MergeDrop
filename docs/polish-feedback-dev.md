# 연출·UI 개선 개발 문서 (이슈 #3)

## 개요

* 머지 드롭 코어(이슈 #1)에 **보는 재미와 정보**를 더한 작업
* 다각형 조각, 최고 점수, 단계별 개수, 머지 이펙트, 게임오버 연출 추가

## 범위

* **포함**
  * 조각: 원 → 정다각형 (삼각형 → 사각형 → … → 13각형), 모양대로 충돌
  * UI: 최고 점수(노란색, 저장), 왼쪽 단계별 개수 패널(현재 통 안 기준)
  * 연출: 머지 파편 이펙트, 게임오버 슬로 모션 → 팝업 → 점수·최고 점수 순서대로 내려옴
* **제외**: 사운드, 타이틀 화면, 한글 폰트

## 설계

### 변경 파일 한눈에 보기

| 구분 | 파일 | 역할 |
| --- | --- | --- |
| 🟡 수정 | `PieceTierTable.cs` | 단계에 변 수·스프라이트 추가 |
| 🟡 수정 | `Piece.cs` | 원 콜라이더 → 다각형 콜라이더 |
| 🟡 수정 | `MergeGame.cs` | 최고 점수, 개수, 이펙트 호출, 게임오버 연출 |
| 🟢 추가 | `MergeBurst.cs` | 머지 파편 이펙트 |
| 🟡 수정 | `GameHud.cs` | BEST, 개수 패널, 팝업 애니메이션 |
| 🟡 수정 | `Editor/MergeDropSceneBuilder.cs` | 다각형 스프라이트·프리팹·HUD 생성 |
| 🟡 수정 | 씬·프리팹·`PieceTierTable.asset` | 빌더로 다시 생성 |
| 🟢 추가 | `02.Art/Poly3~13.png` | 정다각형 스프라이트 |
| 🔴 삭제 | `02.Art/Circle.png` | 더 이상 사용 안 함 |

> 스크립트 위치: `Assets/01.Script/`

---

### 1. 데이터 — `PieceTierTable.cs`

* `Tier`에 `sides`(변 수), `sprite`(도형) 필드 추가
* `Reset()` → `sides = 단계 + 3` (0단계 삼각형 ~ 10단계 13각형)

### 2. 조각 — `Piece.cs`

* `[RequireComponent]` → `CircleCollider2D` 대신 `PolygonCollider2D`
* `Setup()` → 단계 스프라이트 적용 + 콜라이더 꼭짓점 설정
* `RegularPolygon()` 추가 → 첫 꼭짓점이 위를 향하는 정다각형 좌표 계산

### 3. 게임 진행 — `MergeGame.cs`

* `Awake()` → PlayerPrefs에서 최고 점수 읽기, 기본 `fixedDeltaTime` 저장
* `AddScore()` 추가 → 점수가 최고 점수를 넘으면 바로 갱신
* `UpdateCounts()` 추가 (`LateUpdate`) → 통 안 단계별 개수를 HUD로
* `RequestMerge()` → `MergeBurst.Spawn()` 호출 추가
* `GameOverSequence()` 추가 → 1초 슬로 모션 → 물리 정지 → 최고 점수 저장 → 팝업
* `SetTimeScale()` / `ResetTime()` 추가 → 시간 배율 조절·복구
* `Update()` → R은 `CanRestart`(팝업 이후)일 때만

### 4. 이펙트 — `MergeBurst.cs` (추가)

* `Spawn()` → 결과 도형 모양·밝은 색 파편 8개를 가장자리에서 생성
* `Update()` → 퍼지면서 회전·축소·투명해지고 0.4초 뒤 스스로 삭제

### 5. UI — `GameHud.cs`

* `SetScore()` → SCORE + BEST 함께 표시
* `BuildCountRows()` 추가 → 단계별 줄(아이콘 + `× N`) 생성
* `SetCounts()` 추가 → 개수 갱신, 0개 줄은 흐리게
* `PlayGameOver()` 추가 → 페이드 → SCORE 내려옴 → BEST 내려옴 → 안내 문구
* `SlideDown()` 추가 → 위에서 내려오는 애니메이션 (unscaled time)

### 6. 에디터 도구 — `Editor/MergeDropSceneBuilder.cs`

* `CreateSprite()` → 정다각형 텍스처 생성 지원
* `AssignTierShapes()` 추가 → 단계별 `Poly{n}.png` 생성·테이블 연결
* `CreatePiecePrefab()` → `PolygonCollider2D` 사용
* `BuildHud()` → BEST 텍스트, 개수 패널, 팝업(제목·점수·최고 점수·안내) 구성

---

### 주요 연출 값

| 항목 | 값 |
| --- | --- |
| 슬로 모션 | 실제 1초 동안 1 → 0.1배 |
| 팝업 페이드 | 0.2초 |
| SCORE / BEST 내려오기 | 각 0.35초, 사이 0.15초 |
| 머지 파편 | 8개, 0.4초 |
| 최고 점수 저장 키 | `MergeDrop.BestScore` |

## 의의

* 같은 크기라도 **모양으로 단계를 구분**할 수 있어 한눈에 읽기 쉬움
* 다각형 충돌로 쌓이는 모양이 다양해져 **판마다 다른 상황**이 생김
* 개수 패널로 **다음에 무엇을 합칠지** 판단 가능
* 게임오버가 갑자기 끝나지 않고 **결과를 보여 주는 흐름**이 생김
* 연출을 unscaled time으로 분리해 **슬로 모션과 UI가 서로 영향 없음**

## 아쉬운점

* 연출 속도·크기의 체감은 사람이 직접 보며 확인하지 못함 (캡처·수치로만 확인)
* 다각형은 원보다 면적이 작아 같은 반지름이라도 작아 보이고, 밸런스 재조정은 안 함
* 개수 0인 줄의 흐린 색이 배경과 비슷해 잘 안 보일 수 있음
* 새 최고 기록일 때 따로 강조하는 표시가 없음
* 이펙트는 매번 생성·삭제(오브젝트 풀 미사용)

## 개선 및 수정 방안

* 직접 플레이하며 슬로 모션 길이·파편 크기 조정 (모두 인스펙터 값)
* 다각형 면적에 맞춰 `PieceTierTable` 반지름 재조정
* 0개 줄은 회색 아이콘으로 바꾸는 등 대비 개선
* 최고 기록 갱신 시 `NEW BEST!` 표시 추가
* 머지가 잦아지면 `MergeBurst` 오브젝트 풀 적용
