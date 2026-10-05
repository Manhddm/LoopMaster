# Kế hoạch hoàn thiện prototype LoopMaster

> Cập nhật triển khai: scene chơi được và kết quả kiểm tra hiện tại nằm trong [PLAYABLE_PROTOTYPE.md](PLAYABLE_PROTOTYPE.md), luật đã chọn nằm trong [GAMEPLAY_RULES.md](GAMEPLAY_RULES.md). Phần hiện trạng bên dưới ghi nhận thời điểm trước khi triển khai. Android/device và các mechanic nâng cao vẫn là công việc tiếp theo.

Mục tiêu: một bản chơi được trên Android màn hình dọc, sử dụng asset đã chuẩn bị, tái hiện đúng vòng chơi puzzle của game tham khảo và có thể chơi liên tiếp nhiều màn. Triển khai từng giai đoạn; chỉ chuyển bước khi đạt tiêu chí nghiệm thu.

## 1. Hiện trạng đã đối chiếu ngày 05/10/2026

- Project khai báo Unity `2022.3.62f3`. Cần kiểm tra Editor đang chạy, package thực tế được resolve và render pipeline trước khi sửa dependency.
- Có `Level1Demo.unity`, `Gameplay.unity`, `GameScene.unity`; Build Settings bật demo và Gameplay. Chưa chọn scene nào làm entry chính thức.
- `Assets/LoopMaster/Scripts` hiện trống. Project file cũ vẫn liệt kê `LoopPuzzle.cs`, `LoopMasterDemo.cs`, `LoopSafeArea.cs`, `LoopSourceHit.cs`; `LoopMasterDemoSetup.cs` còn sử dụng các type này. Scene demo còn tham chiếu script GUID không tìm thấy trong các `.meta` hiện có. Cần phục hồi source/meta hoặc nối lại scene, rồi xác minh compilation thực tế.
- `DEMO_LEVEL1.md` mô tả mô hình hàng nguồn và ba hộp đích, capacity 8, ánh xạ màu tự chọn và thay vị trí box. Các kết quả Play Mode trong tài liệu là ghi nhận trước đó, chưa được xác minh lại ở checkout hiện tại.
- Có 2.240 file level JSON, nhiều version và cả file thiếu trường `v`; parse JSON thành công không có nghĩa là đã hỗ trợ schema/luật của tất cả màn.
- Level 1 gốc: version 5, 6 box, 20 cube, 10 cube `s=1`, một box `l=2`, một box `e=1` rỗng, một box `t=1`, một path khép kín. Demo cũ chưa áp dụng đầy đủ các dữ liệu này.
- Asset có `CubeBox`, `BoxSingle`, `LongBox`, `OnlyEnterBox`, `BoxLimitedColor`, `ColorLock`, `Cube_Ice`, key/keyhole, font và audio. Sự hiện diện của asset chưa xác nhận shader, pivot, kích thước và liên kết renderer dùng được trong gameplay.
- Tham khảo: `D:/BuildGame/LoopMaster/ExportedProject/Assets/Scripts/Assembly-CSharp`. `GameController.cs` có 173 vị trí `Unsupported`, `BoxInfo.cs` có 38, `BoardController.cs` có 28, `Cube.cs` có 32. Dùng cấu trúc, field và chữ ký hàm làm bằng chứng; không sao chép nguyên bộ decompiled source vào runtime.
- Có WIP về scene, material, Editor và Build Settings. Giữ nguyên các thay đổi ngoài phạm vi triển khai.

## 2. Phạm vi và các luật cần chốt

Prototype bắt buộc gồm: load level, tương tác box, truyền slice qua đường loop, nhận slice, hoàn tất box, các mechanic xuất hiện ở Level 1, win/lose, restart, pause, speed-up, chuyển màn và asset gameplay thật.

Booster nâng cao, inventory/heart/economy, IAP/ads, Flower Rush, Bouncy Lava, Key Hunter, Endless và Mission để sau khi prototype core đạt nghiệm thu. Undo là hạng mục mở rộng sau khi định nghĩa rõ phạm vi hoàn tác.

Điểm quan trọng: `BoxInfo` có cả `PopupSlice`, `PushSlice`, `IsSliceCanJumpIn`, `IsFinished`; `SliceInfo` giữ `SourceBox`, `Type`, `PathIndex`; controller có `CheckInBox`, `JumpSliceToBox`, `JumpSliceToTransfer`. Đây là bằng chứng cấu trúc box–slice–loop–box, nhưng các hàm đang Unsupported nên chưa chứng minh toàn bộ điều kiện nhận/hoàn tất. Không lấy mô hình ba hộp đích của demo làm luật gốc.

Lập `GAMEPLAY_RULES.md` với mỗi luật gồm: mô tả, nguồn bằng chứng, trạng thái xác nhận, ví dụ và ca kiểm thử. Những mục phải chốt trước khi hoàn thiện core:

1. Đầu nào của `c[]` là đầu có thể lấy; một thao tác đẩy bao nhiêu slice; cube `Size` và slice tương ứng thế nào.
2. Box nhận khi rỗng/cùng màu ra sao; có nhận lại slice từ chính nó không; thứ tự ưu tiên khi nhiều box đủ điều kiện.
3. Capacity của Normal/Single/Long; capacity đường được tính theo slot, slice hay nhóm. Không mặc định `Puzzle.l`, tổng màu hoặc số cube ban đầu là capacity.
4. Khi nào box hoàn tất, rời board và ảnh hưởng tiến trình/khóa; khi nào thắng.
5. `i`/`iv2` và version ảnh hưởng điểm nhập/xuất thế nào; chiều chạy, đơn vị `ps`, xử lý điểm cuối lặp.
6. Thời điểm lộ secret, mở color lock, hành vi enter-only và khác biệt Single.
7. Khi đường đầy vẫn có thể giải phóng, khi nào thực sự thất bại; khoảng chờ animation/tác vụ đang diễn ra.
8. Speed-up thay tốc độ nào và có làm thay đổi thứ tự xử lý không.

Nguồn xác nhận bổ sung khi thân hàm không có logic: asset/config/prefab gốc, dữ liệu level theo version, bản game chạy được hoặc video có thao tác rõ ràng. Luật chưa có bằng chứng phải được đánh dấu giả định của prototype; không nghiệm thu là khôi phục chính xác game gốc.

`GroupColorLockConstants` chỉ mô tả bảng màu khóa nhóm; chưa đủ cơ sở để dùng làm bảng ID màu cube toàn game. `LoseType` hiện chứa các mất mát như hearts/stars/event; không dùng enum này để suy ra nguyên nhân deadlock core.

## 3. Các giai đoạn triển khai

| Giai đoạn | Công việc chính | Tiêu chí hoàn thành |
|---|---|---|
| P0 — Nền project | Xác minh Editor/packages/render pipeline; xử lý source và script reference thiếu; chọn entry scene; kiểm tra asset/material | Unity compile không lỗi; scene entry không Missing Script; prefab mẫu hiển thị đúng |
| P1 — Dữ liệu và luật | Map DTO theo reference; phân loại schema/version và feature; chốt bảng luật, palette, capacity, path port | Level 1 import nguyên dữ liệu; trường/feature chưa hỗ trợ được báo rõ; có fixture và lời giải cho core đã chốt |
| P2 — Core puzzle | Box/slice runtime, path simulation, reservation, nhận/đẩy, hoàn tất box, trạng thái win/lose/reset; nối prefab thật | Fixture core đi qua vòng box → loop → box → hoàn tất; không mất/nhân bản slice khi bấm nhanh hoặc đổi tốc độ |
| P3 — Level 1 đúng | Secret, color lock, enter-only, Single; layout/pivot/material và cổng theo dữ liệu gốc | Level 1 giữ đủ 6 box và các flag; chơi thắng, thử đường thất bại, restart; đối chiếu hành vi với bằng chứng tham khảo |
| P4 — Vòng chơi đầy đủ | Loading/Playing/Paused/Won/Lost; HUD, popup, restart/next; chuỗi 5–10 level đã hỗ trợ; feedback và âm thanh | Chơi liên tiếp, chuyển màn/lặp lại không lỗi; UI không click xuyên; save tiến trình đơn giản |
| P5 — Android và hiệu năng | Build lên thiết bị thật; touch/safe area/camera; pause/resume; profiler và soak test | Bộ ca nghiệm thu chạy trên thiết bị; không lỗi shader/input/reset; đạt ngân sách hiệu năng đã chọn |

### P0: ổn định trước khi xây thêm

- Khôi phục runtime từ source có thể kiểm chứng nếu còn bản lưu; nếu viết lại thì chỉ giữ được các phần đã xác minh. Bảo toàn GUID khi có thể, tránh tái tạo toàn bộ scene.
- Kiểm tra version Editor thực tế so với `ProjectVersion.txt`, package resolve và package yêu cầu. Manifest hiện khai báo URP 17.0.1/uGUI 2.0.0; cần xác minh tương thích trong Editor trước khi quyết định đổi Editor hay package.
- Audit asset theo từng nhóm: mesh, pivot, scale, material/shader, texture, collider, anchor cho cube/lock. Tạo prefab gameplay wrapper có tham chiếu tới asset sẵn có.
- Chọn một scene gameplay canonical; giữ scene demo để so sánh nếu còn hữu ích. Không tự gỡ các scene WIP.

### P1: đọc đúng dữ liệu trước

- DTO tách dữ liệu import khỏi runtime mutable. `Puzzle`: `v/h/s/l/ps/b/p/m/g/c/sd`; `BoxData`: `t/i/iv2/p/r/c/lci/l/e/n/lc/al/mc`; `CubeData`: `t/s/k/l/f`; path `c/p`, control point `p/i/o`.
- Parser xử lý vector dạng array trong JSON, giá trị mặc định và các version có bằng chứng; converter chuẩn hóa một lần khi load, không sửa JSON gốc.
- Validator kiểm tra enum/ID, index và liên kết nhóm, control point, capacity, reference asset và feature. Không bỏ qua khóa/flag để cho một màn chạy sai luật.
- Tạo level catalog chỉ gồm các màn đã được validator và gameplay hỗ trợ; không mở tuần tự tất cả 2.240 file ngay.
- Chốt path bằng mẫu vị trí/chiều/cổng nhập-xuất; không tự di chuyển box để phù hợp layout demo.

### P2–P3: gameplay và asset

- Mô hình logic thuần C# giữ state/counter/index; view chỉ hiển thị. Phân biệt game lifecycle với `BoxState` dùng cho đẩy/nhận/mở khóa.
- Simulation xử lý theo tick ổn định. Đặt chỗ trước khi animation bắt đầu; xác định commit/rollback khi tác vụ bị hủy, restart hoặc đổi màn.
- Tính trước bảng distance/path khi load; quản lý slot và khoảng cách tránh chồng lấn; interpolation chỉ phục vụ hình ảnh.
- Xét win/lose sau khi state đã commit và các chuyển giao liên quan được tính đến. Băng chuyền đầy tự nó chưa đủ chứng minh thua.
- Nối các anchor và renderer vào BoxView/CubeView/SliceView; tránh tìm component và tạo material trong tick. Pool slice/effect, tái sử dụng buffer, không LINQ/cấp phát thường xuyên trong vòng mô phỏng.
- Secret không chỉ đổi material: cần quy tắc che/lộ trong logic và view. Color lock, enter-only, Single có fixture riêng, rồi kiểm thử kết hợp trên Level 1.

### P4–P5: flow và kiểm chứng

- Controller chỉ điều phối session và lifecycle. Pause khóa simulation; restart/next hủy animation cũ và khởi tạo session mới; không để callback cũ sửa màn mới.
- Touch/mouse dùng một luồng command, raycast theo layer và chặn khi con trỏ nằm trên UI. Tap trước; chỉ thêm SlidingInput nếu gameplay đã xác nhận cần kéo/trượt.
- HUD hiển thị progress, speed-up, pause/restart, win/lose/next; camera fit board và safe area theo portrait. Dùng font/audio đã có, thêm feedback cho thao tác bị từ chối.
- Lưu level index/settings đơn giản; không cần kéo toàn bộ GameServiceManager/Inventory/Heart vào prototype.
- Profile trên thiết bị Android được chọn. Mục tiêu ban đầu: 60 FPS trên thiết bị kiểm thử, simulation tick không có GC alloc sau warm-up; đo riêng UI/animation/rendering và bộ nhớ sau nhiều lần reset.

## 4. Cấu trúc code đề xuất

Các tên dưới đây là module dự kiến, không phải code đã tồn tại trong checkout:

```text
Assets/LoopMaster/Scripts/
  Data/          PuzzleDto, BoxDto, CubeDto, LevelParser, LevelConverter, LevelValidator
  Gameplay/      PuzzleSession, BoxRuntime, CubeRuntime, SliceRuntime, ConveyorSimulation, PuzzleRules
  Presentation/  BoardController, BoxView, CubeView, SliceView, RoadView
  Flow/          GameController, LevelLoader, ProgressStore
  Input/         GameplayInput, InputGate
  UI/            GameplayHud, WinPanel, FailPanel
  Config/        GameplayConfig, GameplayAssetsConfig
Assets/LoopMaster/Tests/   fixture dữ liệu và kiểm thử luật quan trọng
```

Giữ MonoBehaviour gọn và logic kiểm thử độc lập; chưa cần framework DI, service locator hoặc FSM framework. Dùng thư viện đã có khi phù hợp, không thêm dependency chỉ để dựng prototype. UniTask/LitMotion chỉ phục vụ load/animation có cancellation, không nắm state puzzle.

## 5. Bộ nghiệm thu tối thiểu

- Import: giữ nguyên vị trí/rotation, thứ tự cube, flag và schema; báo lỗi feature chưa hỗ trợ bằng tên level/box/field.
- Truyền: màu phù hợp/không phù hợp, box rỗng, thiếu chỗ, nhiều thao tác liên tiếp, nhiều box tranh nhận, wrap path và speed-up.
- Bảo toàn: số slice/cube và trạng thái đích/nguồn theo luật đã chốt; không vượt capacity hoặc nhận hai lần; hoàn tất box chỉ xử lý một lần.
- Mechanic: secret, color lock, enter-only, Single, kết hợp các mechanic của Level 1.
- Flow: thắng, kẹt thực sự, đầy nhưng còn thoát được, pause/resume, restart giữa animation, next level khi callback cũ còn đang kết thúc.
- Mobile: touch vật lý, tap UI không xuyên board, portrait/safe area, background/resume và bố cục ít nhất hai tỉ lệ màn hình.
- Độ ổn định: tối thiểu 20 vòng restart/chuyển màn; theo dõi active objects, pending tasks, subscription, GC và memory.

Kiểm chứng theo ba mức riêng: logic tests → Unity Console/Play Mode → Android build trên thiết bị. Compile hoặc fixture synthetic pass không thay thế bằng chứng gameplay trên thiết bị hay đối chiếu game gốc.

## 6. Sau khi core đạt nghiệm thu

Mở rộng lần lượt Long/LimitedColor, group color lock/key, number lock, adjacent lock, rồi surprise/cover/linked/fixed khi có level và luật xác nhận. Mỗi mechanic cần fixture riêng và level tích hợp; không bật chỉ vì có prefab.

Mẫu dữ liệu đã tìm thấy để khảo sát (không phải thứ tự mở khóa mechanic): Level100 — box number lock; Level101 — group/key; Level1000 — Long/LimitedColor; Level1029 — adjacent lock; Level1343 — cube number lock; Level1847 — surprise data. Sau đó mới cân nhắc Undo/booster và các mode/event.

Hạng mục bắt đầu: P0 + bảng luật P1. Mốc chơi thử đầu tiên là core box–loop–box bằng fixture đã xác minh; mốc prototype đúng đầu tiên là Level 1 với đủ dữ liệu và mechanic gốc, không còn các giả định riêng của demo.
