# 사운드 디자인

## 분위기

통통 튀는 · 아늑한 · 8비트 레트로

## 효과음

| 순간 | 파일 | 톤 규칙 |
| --- | --- | --- |
| 블럭 드롭 | `falling-planetspawn.wav` | 짧고 가볍게. 머지보다 작게 |
| 블럭 머지 | `mergepop.wav` | 밝은 "팡". 가장 중심이 되는 소리 |
| 블럭 발사 | `attackfirebullet.wav` | 아주 짧게. 자주 나므로 작게 |
| 적 명중 | `attackhit.flac` | 짧은 "탁". 발사보다 살짝 크게 |
| 적 처치 | `enemydie.wav` | 터지는 소리. 명중보다 크고 시원하게 |
| 행성 피격 | `hitplanet.ogg` | 묵직하고 낮게. 위험을 알리게 |

- 모든 효과음은 같은 계열 파형(8비트 느낌)으로 맞춘다
- 자주 나는 소리(발사·명중)는 작게, 드문 소리(머지·처치·피격)는 크게 해서 중요한 소리가 묻히지 않게 한다
- 파일은 `Assets/05.Sound`에 둔다

## 사운드 매니저 (SoundManager)

### 하는 일
게임의 모든 효과음을 한 곳에서 재생한다. 씬의 `Game` 오브젝트에 하나 붙어 있고, 소리는 같이 붙은 `AudioSource`의 `PlayOneShot`으로 낸다.

### 쓰는 법
소리를 낼 곳에서 한 줄만 부른다. 참조 연결이나 `GetComponent`는 필요 없다.

```csharp
SoundManager.Play(SoundManager.Kind.Merge);
```

- `Play`는 `static` 함수라 클래스 이름으로 바로 부른다
- SoundManager가 `Awake`에서 자기 자신을 `instance`에 저장하고, `Play`는 그 instance로 소리를 낸다
- 부르는 쪽은 종류(`Kind`)만 넘긴다. 어떤 파일을 어떤 볼륨으로 낼지는 SoundManager가 정한다

### 지금 연결된 곳

| 종류 | 부르는 곳 | 순간 | 파일 | 볼륨 | 최소 간격(초) |
| --- | --- | --- | --- | --- | --- |
| `Drop` | `DropController`, `PauseMenu`·`TitleScreen` | 블럭을 떨어뜨릴 때, 효과음 슬라이더를 움직일 때(크기 미리 듣기) | `falling-planetspawn.wav` | 0.5 | 0 |
| `Merge` | `MergeGame` | 블럭이 합쳐질 때, 모행성 대폭발 | `mergepop.wav` | 0.5 | 0.03 |
| `Fire` | `BlockAttack`, `UfoEnemy` | 블럭이 쏠 때, UFO가 쏠 때 | `attackfirebullet.wav` | 0.25 | 0.06 |
| `Hit` | `BlockProjectile`, `Satellite` | 투사체가 적에 맞을 때, 위성 충격파 | `attackhit.flac` | 0.3 | 0.06 |
| `EnemyDie` | `EnemySpawner` | 적을 처치할 때 | `enemydie.wav` | 0.4 | 0.05 |
| `PlanetHit` | `EnemySpawner`, `UfoProjectile`, `MergeGame` | 메테오가 행성에 닿을 때, UFO 투사체가 행성에 맞을 때, 금단 벌칙, 모행성 대폭발 | `hitplanet.ogg` | 0.5 | 0.05 |

- 새 소리 파일은 아직 없다. UFO·위성·금단·대폭발은 위 6개 소리를 다시 쓴다.

### 겹침 방지
소리마다 최소 간격이 있다. 블럭 여러 개가 동시에 쏴도 간격 안의 같은 소리는 한 번만 난다. 간격은 슬로모션에도 같게 실제 시간(`Time.unscaledTime`)으로 잰다.

### 값 바꾸기
파일·볼륨·간격은 `MergeDropSceneBuilder`의 `Sounds` 표에서 바꾸고 Build Scene을 실행한다. 인스펙터에서 바꾼 값은 Build Scene을 다시 하면 덮어써진다.

### 새 소리 넣는 법
1. 파일을 `Assets/05.Sound`에 넣는다
2. `SoundManager.Kind`에 이름을 추가한다 (예: `GameOver`)
3. `MergeDropSceneBuilder`의 `Sounds` 표에 파일·볼륨·간격을 적는다
4. 소리 낼 곳에서 `SoundManager.Play(SoundManager.Kind.GameOver);`를 부른다
5. Build Scene을 실행한다

### 왜 싱글톤으로 만들었나
- 스태틱 클래스는 씬에 붙일 수 없어 `AudioSource`와 인스펙터의 클립을 쓸 수 없다
- 이벤트는 소리 6개마다 이벤트와 구독·해제 코드가 생겨, 소리만 반응하는 지금은 과하다
- 싱글톤은 씬에 붙어 인스펙터를 쓰고, 부르는 쪽은 한 줄이면 된다
- SoundManager가 씬에 없거나 파일이 빠져도 에러 없이 소리만 안 난다

고르는 기준: 그 순간에 소리만 반응하면 직접 호출, 소리·UI·연출 등 여러 개가 같이 반응하면 이벤트.

### 이벤트로 바꿀 때 (예시)
SoundManager는 그대로 하나이고 `Play`도 하나다. 이벤트는 `Play`를 부르는 또 다른 입구일 뿐이다.

```csharp
// MergeGame.cs: 방송만 한다 (SoundManager를 모름)
public static event System.Action OnGameOver;
OnGameOver?.Invoke();

// SoundManager.cs: 방송을 듣고 자기 Play를 부른다
void OnEnable()  => MergeGame.OnGameOver += HandleGameOver;
void OnDisable() => MergeGame.OnGameOver -= HandleGameOver;
void HandleGameOver() => Play(Kind.GameOver);
```

## 아직 없는 소리 (예정)

| 순간 | 톤 규칙 |
| --- | --- |
| 금단 경고(궤도 걸침) | 낮고 반복되는 "삐". 짜증 나지 않게 짧게 |
| 게임오버 | 내려가는 음, 1초 안팎 |
| 버튼 | 아주 짧은 클릭 |
| 머지 단계별 음높이 | 단계가 오를수록 음이 높아짐 |

## BGM

| 곡 | 파일 | 볼륨 | 재생 |
| --- | --- | --- | --- |
| Moonbeam | `Waterflame x F-777 - Moonbeam.mp3` | 0.6 | 씬 시작부터 반복 |

- 느긋한 템포, 밝은 장조, 끊김 없이 반복 재생
- 효과음을 가리지 않게 작게 (효과음 볼륨 0.25~0.5와 비슷하게)
- 타이틀 화면부터 나오고, R 재시작·게임오버에도 멈추지 않고 이어서 재생한다
- 파일은 효과음과 같이 `Assets/05.Sound`에 둔다

### 사운드 매니저에서 BGM 재생
- SoundManager에 BGM 전용 `AudioSource`를 하나 더 둔다. 효과음은 기존 `AudioSource`의 `PlayOneShot`, BGM은 새 `AudioSource`의 `loop` 재생으로 나눠서 서로 끊지 않게 한다
- 부르는 쪽 코드는 없다. SoundManager가 시작할 때 스스로 재생한다
- BGM 볼륨에도 `masterVolume`을 곱한다
- 플레이어가 메뉴에서 고르는 크기(`SoundManager.SfxVolume`, `SoundManager.BgmVolume`, 0~1)를 효과음·BGM 볼륨에 한 번 더 곱한다. `PlayerPrefs`에 남는다. (#141)
- 클립·볼륨은 `MergeDropSceneBuilder`에서 효과음 `Sounds` 표처럼 연결하고 Build Scene을 실행한다

## 출처

| 파일 | 출처 | 라이선스 |
| --- | --- | --- |
| `falling-planetspawn.wav` | - | - |
| `mergepop.wav` | - | - |
| `attackfirebullet.wav` | - | - |
| `attackhit.flac` | - | - |
| `enemydie.wav` | - | - |
| `hitplanet.ogg` | - | - |
| `Waterflame x F-777 - Moonbeam.mp3` | F-777 x Waterflame - Moonbeam (https://www.youtube.com/watch?v=HBiM-h9rEDA) | CC0 |
