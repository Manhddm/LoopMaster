# LoopMaster — prototype chơi được

Scene chính: `Assets/LoopMaster/Scenes/LoopMasterPrototype.unity`.

## Chạy

1. Mở scene trên bằng Unity **2022.3.62f3**, nhấn **Play**.
2. Game View có preset **Loop Prototype (540x960)**. Chọn preset này để xem màn hình dọc.
3. Click/chạm khay để đưa nhóm màu liên tiếp ở đầu khay lên loop. Khay rỗng hoặc có màu đầu trùng sẽ nhận slice.
4. Dùng **UNDO**, **RESTART**, **SPEED x1/x3**, **Pause/Resume**. Bấm **LEVEL** để chọn màn; thắng có **NEXT LEVEL**.

Catalog hiện tại: **1, 2, 5, 6, 7, 8, 9, 10**, dùng các JSON cùng tên trong `Assets/LoopMaster/Levels`. Level 1 là màn khởi đầu. Các màn 3–4 chứa mechanic map/number lock chưa hỗ trợ nên không đưa vào dropdown.

Setup đã gán prefab khay, mesh cube/slice, icon màu/secret, palette gốc, font Jua và audio sẵn có. Material URP riêng nằm trong `Assets/LoopMaster/Prototype/Materials`, không sửa material asset gốc. Scene có camera fit board, safe area, EventSystem/Input System và HUD đã nối listener. Build Settings bật scene prototype làm entry.

Material prototype tạm thời dùng **URP Unlit** (14 màu, secret, tray, road, rail). Setup tạo mới cũng mặc định Unlit; có menu **Loop Master > Use Unlit Prototype Materials** để áp dụng lại.

`VitalRouter.Unity 2.8.0` (UPM) dùng kèm core NuGet `VitalRouter 2.8.0` đã khai báo trong `Assets/packages.config`. NuGetForUnity restore DLL core và Source Generator; nếu checkout mới chưa có DLL, dùng **NuGet > Restore Packages** trước Play.

DTO dùng tên rõ nghĩa với `JsonProperty`, giữ nguyên key JSON. Ví dụ: `v → Version`, `s → Size`, `l → PathLength`, `ps → PathSectionDistance`, `b → Boxes`, `p → Paths`. Trong control point, `p/i/o` tương ứng `Position/IncomingHandlePosition/OutgoingHandlePosition`; hai handle là vị trí tuyệt đối. `ConveyorPath.SampledPoints` là các điểm đã lấy mẫu, `TotalLength` là độ dài hình học và `SampleSpacing` là khoảng cách lấy mẫu; khác với trường `PathLength` gốc được prototype dùng để tính capacity.

**Loop Master > Setup Playable Prototype** mở và cập nhật preview của scene hiện có. Các scene khác đang mở được giữ lại; controller tắt root của chúng trong phiên Play để tránh camera/EventSystem chạy chồng. Thay đổi này được Unity phục hồi khi thoát Play.

## Đã kiểm chứng ngày 05/10/2026

| Kiểm tra | Kết quả |
|---|---|
| Compile trong Editor 2022.3.62f3 | Pass |
| UPM resolve | URP 14.0.12, uGUI 1.0.0 |
| Level 1 JSON | 6 khay, 20 cube = 200 slice; secret, color lock, enter-only giữ trong model |
| Logic và lời giải Level 1 | Thắng sau 19 lệnh gửi; hoàn tất 5 khay, giải phóng 200 slice |
| Controller thực trong Play Mode | Win, restart, pause, Undo slice đang di chuyển: pass |
| Controller Level 10 | Replay lời giải 34 lệnh gửi: thắng, hoàn tất 9 khay; tổng 360 slice được bảo toàn |
| Nạp/reset catalog | 20 vòng; tổng slice luôn được bảo toàn |
| Deadlock, loop đầy nhưng còn nhận được, thiếu chỗ gửi cả nhóm | Pass bằng fixture logic |
| GC của mô phỏng | 500 `PuzzleSession.Tick()` sau warm-up: 0 byte trên thread kiểm tra |
| Input | Mouse, click/release Restart qua EventSystem, touch mô phỏng, dropdown nạp Level 10: pass |
| Hình ảnh | Đã xem Game View 540x960; khay Single và enter-only có nền, khóa không che cả khay |

Lệnh menu kiểm tra: **Validate Level 1 Logic**, **Validate Runtime Win And Restart**, **Validate Selected Level Win**. Hai lệnh runtime cần Play Mode. Bằng chứng tạm thời nằm trong `Temp/LoopSetup`; Unity có thể xóa thư mục này. Ảnh lưu lâu dài ở `Docs`.

## Phạm vi và giới hạn

- Đây là core prototype có luật được định nghĩa tại [GAMEPLAY_RULES.md](GAMEPLAY_RULES.md). Nhiều hàm reference bị `Unsupported`, vì vậy chưa xác nhận hành vi 1:1 với bản game gốc.
- Normal/Single đang dùng cùng capacity 4 cube; mỗi cube có 10 slice. Capacity loop được diễn giải là `l × 10`. Cổng lấy theo pose khay, chưa khôi phục mapping index `i/iv2` theo version.
- JSON và vị trí XZ được giữ; đường hiển thị chiếu lên mặt phẳng y=0.2. Layout Level 10 được lấy từ `Level10.json` hiện có, có thể khác màn trong ảnh tham khảo.
- Chưa có LongBox, number/adjacent/group lock, cube key/fixed, map transfer, booster/economy/event hay save progression. Validator báo lỗi khi gặp những feature đã liệt kê chưa hỗ trợ.
- Chưa build/chạy trên thiết bị Android. Touch mô phỏng, 0 byte tick và ảnh Editor không phải bằng chứng hiệu năng hoặc input trên thiết bị thật.
