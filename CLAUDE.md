# merge-drop

머지 드롭 퍼즐 개인 과제. (테마 한 줄)

## 환경

- Unity 6000.7.0f1, URP 2D
- 입력은 Input System (새 Input System 전용 설정이므로 `UnityEngine.Input` 사용 금지)
- Unity 스킬은 Unity 플러그인으로 사용.

## 폴더

- 스크립트: `Assets/01.Script/`
- 문서: `docs/` 아래 영문 kebab-case, 주제별로 파일 분리

## 확인 방법

- 코드 수정 후 `unity recompile --project-path .` → `unity command console get --project-path . --level error`
- 에러 0개를 확인한 뒤 완료 보고

## 작업 규칙

- 이슈마다 브랜치: `feature/<번호>-<slug>`, `fix/<번호>-<slug>`
- PR 본문에 `Closes #<번호>`. `main`에 직접 커밋하지 않음

## 하지 말 것

- `.meta` 파일, 씬·프리팹 파일을 텍스트로 직접 수정
- `ProjectSettings/`, `Packages/packages-lock.json` 직접 수정
