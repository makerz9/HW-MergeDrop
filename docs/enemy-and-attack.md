# 적과 조각 공격

길 지형([path-terrain.md](path-terrain.md)) 위로 네모 적이 지나간다. (조각 공격은 #26에서 추가)

## 적 (`Enemy.cs`, `EnemySpawner.cs`)

| 항목 | 값 |
| --- | --- |
| 모양 | 네모(`Square.png`), 크기 0.8, 빨간색 |
| 체력 | 10 (머리 위 체력바로 표시) |
| 이동 | 초당 1.5, 웨이포인트를 순서대로 따라 A(왼쪽 위 입구) → B(오른쪽 위 입구) |
| 생성 | 3초마다 A에서 하나 |
| 끝 | 체력 0이 되거나 B에 닿으면 사라진다 (B 도착 벌칙은 아직 없음) |

- 물리(Rigidbody/콜라이더) 없이 transform으로 움직이므로 조각·벽과 부딪히지 않는다. 입구 뚜껑도 그냥 지나간다.
- 게임오버 중에는 적이 멈추고 새 적도 나오지 않는다.
- 재시작(`MergeGame.Restart`)하면 `Restarted` 이벤트를 받아 스포너가 적을 모두 지운다.

수치는 `MergeDrop/EnemySpawner` 오브젝트의 `EnemySpawner` 인스펙터에서 바꾼다.
