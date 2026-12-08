# 이펙터 교체 UI

- 로비에서 이펙터 교체 구역을 클릭하거나 가까이서 E를 누르면 연다. 기존 로비 화면에 불투명도 **80%**의 검은 막을 씌운다.
- 위쪽에는 현재 장착한 이펙터, 왼쪽 중앙에는 보유 이펙터를 **6열 격자**로 표시한다. 장착해도 보유 목록에서 제거하지 않는다.
- 구현된 항목은 **딜레이·디스토션·오버드라이브·퍼즈 4개**다. 딜레이는 기존 `echo` 저장 ID와 잔상 공격을 유지한다. 나머지 저장 ID는 `distortion`, `overdrive`, `fuzz`다.
- 방향키로 보유 항목 → 오른쪽 장착 버튼, 보유 항목 → 위쪽 장착 슬롯, 뒤로가기 사이를 이동한다. 장착 슬롯이 비어 있으면 건너뛴다.
- 파란 테두리는 현재 포커스를 표시한다. 항목을 선택하는 것만으로 장착·해제되지 않는다. 마우스와 방향키 모두 같은 포커스를 사용한다.
- 아래 보유 목록에서 Enter / E 또는 클릭으로 항목을 선택하면 오른쪽 회색 패널 아래 버튼으로 포커스가 이동한다. 여기서 다시 Enter / E 또는 클릭으로 장착·해제한다. 이미 장착한 항목이면 버튼에 **해제**를 표시한다.
- 장착 슬롯은 최대 1개이며 해제하면 빈 상태가 된다. `EffectorEquipment`가 저장하고 전투 HUD와 잔상 효과가 변경 이벤트를 받아 갱신된다.
- 새 이펙터의 목록·장착 슬롯·HUD는 기존 페달 그림에 노랑(디스토션)·주황(오버드라이브)·보라(퍼즈) 틴트를 사용한다. 전용 그림은 아직 없다. 오버드라이브 HUD에는 사용 횟수와 `강화 준비`를 표시한다.
- Esc 또는 왼쪽 위 뒤로가기로 닫는다. 메뉴를 열었던 E는 재입력할 때까지 무시한다. 메뉴를 닫으면 이전 시간 배율과 플레이어 조작 상태를 복구한다.
- 로비 씬 하이어라키의 **EffectorMenu**는 비활성 상태로 저장되어 있다. 에디터에서 활성화하면 UI를 미리 보고 자식 오브젝트를 편집할 수 있다. 플레이 중에는 같은 인스턴스를 켜고 끄며, 닫아도 삭제하지 않는다.
- 프리팹: `Assets/Resources/Effector/EffectorMenu.prefab`. `Tools/BuildEffectorMenu.cs`의 `Run`으로 재생성하고 `PlaceInLobby`로 로비에 배치할 수 있다. 배경 불투명도는 `ScreenDimmer`의 Image Color 알파로 조절한다.
- 검증: Play 모드에서 `Tools/EffectorMenuValidation.cs`의 `EffectorMenuValidation.Run`을 실행한다. 실제 장착 상태를 검사한 뒤 원래 저장값을 복구한다.
- 검증: Play 모드 동작 검사에는 씬 인스턴스 재사용, 닫은 뒤 유지, 배경 불투명도 80% 확인을 포함한다. 13개의 임시 항목을 사용하는 배치 검사는 16:9·와이드·4:3을 확인하며 임시 항목을 저장하지 않는다.

## 딜레이 페달 그림

- 파일: `Assets/Resources/Effector/DelayPedal.png`
- 사용자가 지정한 주색: **#3498DB**. 세로형 파란 금속 페달, 검은 노브 2개, 은색 풋스위치와 검은 고무 패드.
- 내장 `image_gen`으로 새로 생성했다. 투명 RGBA PNG 원본을 보존하며 Unity에서는 Single Sprite, Point 필터, 밉맵 없음으로 가져온다. 글자와 상표는 그림에 넣지 않고 UI 텍스트로 표시한다.
- 생성 원본은 이 프로젝트를 위해 요청한 AI 생성물이며 외부 에셋 팩은 사용하지 않았다. 생성 도구의 이용약관이 적용된다.

최종 생성 프롬프트:

```text
Use case: stylized-concept.
Asset type: a single production-ready inventory icon for a 2D pixel-art guitar action game in a gritty music workshop.
Primary request: draw one original electric guitar DELAY effect stompbox pedal, upright and facing the viewer straight-on from slightly above, with a rectangular vertical silhouette similar to a compact classic guitar effects pedal. The metal enclosure's main flat color must be #3498DB (RGB 52,152,219), with darker blue side shading and restrained light blue edge highlights. Two large round charcoal knobs along the top, a small cyan indicator LED, one silver circular footswitch in the middle-lower section, and a black rubber footpad near the bottom. Clearly readable as a guitar effect pedal at a tiny 90-by-130-pixel game UI size. Original unbranded design. No lettering, text, labels or logos; the game supplies the name.
Style/medium: detailed but clean hand-painted pixel-art game inventory sprite, crisp stepped dark outlines and simple pixel clusters, limited shades, matching a dim industrial 2D pixel-art workshop, not photorealistic, not 3D plastic render.
Composition: exactly one pedal, vertically centered, full object fully visible, fills most of a portrait-shaped area in the middle of a square canvas with a small even transparent margin. Fully transparent alpha background with no scenery, floor, cast shadow, checkerboard, border, glow cloud, duplicates, or extra objects. Only the blue pedal.
```
