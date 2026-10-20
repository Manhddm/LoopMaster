# Luật core gameplay hiện tại

Tài liệu này mô tả behavior của code hiện tại, không khẳng định khôi phục đầy đủ luật game gốc. Dữ liệu/export chỉ chứng
minh schema và cấu hình; thân hàm `Unsupported` không chứng minh gameplay.

Các dòng cũ về từ chối toàn bộ nhóm khi thiếu capacity, secret reveal, undo và speed x3 đã không khớp với session trước
refactor. Refactor giữ behavior của code; tài liệu được sửa theo behavior đó.

| Luật                  | Behavior được giữ                                                                                                              |
|-----------------------|--------------------------------------------------------------------------------------------------------------------------------|
| Đơn vị                | 10 slice/cube; Normal 4 cube, Long 6 cube; Single dùng 4 nhưng bị đánh dấu unsupported                                         |
| Chọn nhóm             | Lấy từ cuối stack, cùng màu liên tiếp; dừng ở secret/fixed/number lock/group/surprise                                          |
| Giới hạn đích         | Gửi tối đa `min(groupSlices, nearestReceiver.AvailableSlices)`; phần dư ở lại nguồn                                            |
| Không có đích phù hợp | Vẫn được gửi cả nhóm lên path nếu path đủ capacity                                                                             |
| Giới hạn path         | `PathLength × 10`; từ chối atomically nếu batch được chọn vượt `Available`                                                     |
| Reservation path      | Giữ chỗ cả batch ngay lúc gửi; gồm pending và slice đang bay ra                                                                |
| Reservation box       | Giữ chỗ khi `BeginReceive` được đặt lịch, trước khi nội suy nhận kết thúc                                                      |
| Box rỗng              | Reservation đầu tiên chốt màu nhận; các slice màu khác không được xen vào                                                      |
| Box đang gửi/nhận     | Emission đang hoạt động chặn gửi/nhận; reservation nhận chặn gửi tiếp                                                          |
| Color lock            | Chặn gửi và completion; code hiện tại vẫn cho nhận. Completion cùng màu mở lock trong PuzzleSession; router chỉ chạy hiệu ứng                                |
| Tự nhận               | Được nhận slice do mình gửi kể cả trong vòng đầu tiên                                            |
| Emission gate         | Một batch/path theo thứ tự lệnh; upstream giữ spacing, downstream tiếp tục; mở gate khi hết pending và flight                  |
| Chuyển động           | Speed 3, spacing 0.15, emission 0.25 s, receiving 0.25 s; giữ substep và interpolation hiện tại                                 |
| Open spline           | Gameplay vẫn wrap theo chiều dài, như trước refactor                                                                           |
| Port                  | Project `Position + rotation × forward × 1.75`; giữ nguyên `PathIndex/PathIndexV2` trong DTO                                   |
| Reassembly            | Slice commit theo thứ tự buffer hiện tại; cube đầy 10 slice rồi mới tạo cube tiếp theo                                         |
| Completion            | Box đầy cùng màu, không reservation và không bị lock/unsupported/secret/group/surprise; ghi `CompletedUnits`, trả cube về pool |
| Thắng                 | `CompletedUnits == TotalUnits`                                                                                                 |
| Thua                  | Path đầy, hết pending/emitting/receiving và không có drain/action (kẹt 5s countdown cứu hộ bằng Undo hoặc thất bại); chỉ tắt failure detection khi có mechanic ngoài phạm vi |
| Hoàn tác (Undo)       | Hỗ trợ hoàn tác nước đi gần nhất (thu hồi slice trên đường/ở khay đích về khay nguồn kèm animation rollback và fade in)     |
| Pause / Lifecycle     | Vòng đời và Pause do GameFSM / BoardController quản lý ngoài PuzzleSession; PuzzleSession chỉ báo trạng thái Playing/Won/Failed |
| Chưa hỗ trợ           | Speed x3, Single, number/multi/adjacent lock, linked/group, cover, surprise và port index gốc chưa được xác minh |

`Box`, `Cube`, `Slice` là nguồn trạng thái của từng actor. `PuzzleSession` (kết hợp các hệ thống con `RoadLedger`, `PathTrafficSystem`, `SliceConveyor`, `PuzzleRuleEvaluator`, `PuzzleUndoService`) giữ trạng thái chung và điều phối gameplay.

Secret được reveal khi cube trở thành trên cùng lúc bind hoặc lấy hết cube phía trên. Secret không còn là mechanic unsupported.
