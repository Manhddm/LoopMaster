# Luật core của prototype

Nguồn reference: `D:/BuildGame/LoopMaster/ExportedProject/Assets/Scripts/Assembly-CSharp`. Asset/config và level là bằng chứng về dữ liệu; những thân hàm `Unsupported` không chứng minh luật chạy.

| Luật | Bằng chứng / trạng thái | Kiểm chứng prototype |
|---|---|---|
| 10 slice/cube; khay Normal có 4 cube | Hằng số `GameData.SliceCountPerGroup`, `NormalCubeCapacity` | Level 1: 200 slice; đủ 40 slice cùng màu hoàn tất một khay |
| Palette 1 đỏ, 2 xanh dương, 3 vàng, 4 xanh lá, 5 tím… | Mảng CubeColors trong exported `GameAssetsConfig.asset` | Wrapper gán đủ 14 material/icon theo ID |
| Box → slice → loop → box | Cấu trúc `BoxInfo.PopupSlice/PushSlice`, `SliceInfo.SourceBox/Type/PathIndex`, controller | Model commit chuyển giao; view chỉ nội suy vị trí |
| Lấy cuối `c[]`, gửi cả nhóm màu liên tiếp nhìn thấy | Luật prototype; chưa xác nhận toàn bộ thân hàm gốc | Không đủ capacity: từ chối cả nhóm, không thay trạng thái |
| Khay rỗng/cùng màu đầu nhận; không nhận slice do chính nó gửi | Luật prototype | Bảo toàn tổng slice; Level 1 có lời giải |
| Box có pending emission không nhận/gửi tiếp | Luật prototype, tránh xung đột chuyển giao | Bấm lại khi pending bị từ chối; reservation giữ chỗ ngay khi gửi |
| Capacity loop = `l × 10` | Diễn giải prototype, cần đối chiếu bản game chạy | Level 1 l=5 → 50; Level 10 l=6 → 60; reservation không vượt giới hạn |
| Hoàn tất khi 4 cube đầy cùng màu; xóa 40 slice, mở khóa cùng màu | Luật prototype; color-lock flag/màu có trong JSON | Real controller thắng Level 1 và mở lock blue |
| Secret lộ khi trở thành đầu khay sau lệnh gửi | Luật prototype; flag `s` xác nhận ở dữ liệu | Undo khôi phục secret trước lệnh |
| Enter-only nhận được nhưng không gửi | Ý nghĩa flag và asset reference; điều kiện chi tiết chưa khôi phục | Khay enter-only rỗng Level 1 được nạp; gửi bị từ chối |
| Single dùng capacity 4; mesh kéo dài ở wrapper | Chọn cho prototype để giữ đủ dữ liệu; khác biệt Single gốc còn thiếu | Không bỏ cube khỏi JSON; collider/view đủ 4 vị trí |
| Port là điểm loop gần pose khay + forward 1.75 | Luật dựng scene, `i/iv2` vẫn giữ trong DTO | Nạp được catalog; giữ nguyên pose XZ và hướng khay |
| Loop đầy chưa đủ gây thua | Luật prototype | Fixture đầy còn receiver vẫn drain; deadlock không receiver/action/pending thì thua |
| Thắng khi toàn bộ slice đã hoàn tất, không còn reservation | Luật prototype | Level 1: Completed=5, Cleared=200, Occupied=0 |
| Undo một lệnh gửi gần nhất | Snapshot cả pending, slot, cube, secret, lock, progress | Undo trong Play Mode khôi phục cả slice đang chạy |
| Speed x3 đổi tốc độ tick, pause dừng commit | Luật flow prototype | Pause giữ model; cùng thứ tự cập nhật khi đổi tốc độ |

`PuzzleSession` là nguồn trạng thái duy nhất. Slice pool và buffer slot/movement được tạo khi load; tick không dùng LINQ, coroutine hoặc tạo danh sách mới. GC của UI/audio/rendering chưa được profile toàn bộ.
