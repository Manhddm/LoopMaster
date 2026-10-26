# Luật core gameplay hiện tại

Tài liệu này mô tả behavior của code hiện tại, không khẳng định khôi phục đầy đủ luật game gốc. Dữ liệu/export chỉ chứng
minh schema và cấu hình; thân hàm `Unsupported` không chứng minh gameplay.

Các dòng cũ về từ chối toàn bộ nhóm khi thiếu capacity, secret reveal, undo và speed x3 đã không khớp với session trước
refactor. Refactor giữ behavior của code; tài liệu được sửa theo behavior đó.

| Luật                  | Behavior được giữ                                                                                                              |
|-----------------------|--------------------------------------------------------------------------------------------------------------------------------|
| Đơn vị                | 10 slice/cube; Normal 4 cube, Long 6 cube; Single dùng 4 nhưng bị đánh dấu unsupported                                         |
| Chọn nhóm             | Lấy từ cuối stack, cùng màu liên tiếp; dừng ở secret/fixed/number lock/group/surprise                                          |
| Giới hạn đích         | Ngân sách = `min(groupSlices, nearestReceiver.AvailableSlices)`; phần dư ở lại nguồn                                           |
| Không có đích phù hợp | Vẫn được gửi cả nhóm lên path nếu path đủ capacity                                                                             |
| Giới hạn path         | Ngân sách = `min(ngân sách đích, RoadAvailable)`; `PathLength × 10` là tổng capacity                                            |
| Không nhả nửa cube    | Batch chỉ gồm các cube **trọn vẹn** lọt vào ngân sách; cube kế tiếp không đủ chỗ thì dừng trước nó (không nhả slice nào). Batch = 0 → `PathFull`, không reserve, không đổi state. Ví dụ: còn 32/40 slice mà cube trên cùng có 10 slice → không nhả; cube 8 slice → nhả đủ 8 |
| Hiển thị slot (UI)    | UI đếm theo **ô cube**, làm tròn lên: `ceil(RoadOccupied / 10)` trên `ceil(RoadCapacity / 10)`. 35/70 slice → `4/7`; cube nhả thêm 5 slice vẫn giữ `4/7` |
| Reservation path      | Giữ chỗ cả batch ngay lúc gửi; gồm pending và slice đang bay ra                                                                |
| Reservation box       | Giữ chỗ khi `BeginReceive` được đặt lịch, trước khi nội suy nhận kết thúc                                                      |
| Box rỗng              | Reservation đầu tiên chốt màu nhận; các slice màu khác không được xen vào                                                      |
| Box đang gửi/nhận     | Emission đang hoạt động chặn gửi/nhận; reservation nhận chặn gửi tiếp                                                          |
| Color lock            | Chặn gửi và completion; code hiện tại vẫn cho nhận. Completion cùng màu mở lock trong PuzzleSession; router chỉ chạy hiệu ứng                                |
| Number lock (BoxNumLock) | Chặn nhận (`CanReceive`/`CanReceiveColor`) và chặn Swap/Shuffle khi `NumLock > 0`; vẫn được gửi cube. Mỗi khay hoàn thành (bất kỳ màu) giảm 1 điểm ở mọi khay số; về 0 thì vỡ băng và thành khay thường. Lớp phủ `BoxNumLock` chỉ lo hiển thị số + hiệu ứng vỡ, luật nằm trong `Box`/`PuzzleRuleEvaluator` |
| Tự nhận               | Được nhận slice do mình gửi kể cả trong vòng đầu tiên                                            |
| Emission gate         | Chặn lát trên đường ray trước miệng khay đang nhả (cách 3 * SliceSpacing); kiểm tra 3 điểm đáp sạch bóng trước khi nhả; mở gate khi đợt nhả kết thúc và các lát bắt đầu lăn bánh |
| Chuyển động           | Speed 3, spacing 0.11, catch-up boost 1.5x cho chuỗi lát cùng màu; 3 điểm đáp ở miệng khay theo tỉ lệ 3-3-4 từ xa ra gần; emission 0.2 s, receiving 0.35 s (chuẩn DOParabolaJumpTo: OutQuad lên đỉnh, InQuad hạ cánh; jumpHeight 2.0f); scale lát lerp 1.0 ↔ 0.7 theo tiến trình nhảy và hard-snap đúng giá trị đích khi tiến trình đạt 1.0 (lúc chuyển sang `OnPath` và khi trả về pool luôn ép về scale chuẩn của ray); lát đứng chờ nhả xong mới xuất phát và cả đợt giữ 1.0x cho tới khi nhả xong mới được boost; giữ substep |
| Open spline           | Gameplay vẫn wrap theo chiều dài, như trước refactor                                                                           |
| Port                  | Project `Position + rotation × forward × 1.75`; giữ nguyên `PathIndex/PathIndexV2` trong DTO                                   |
| Reassembly            | Slice commit theo thứ tự buffer hiện tại; cube đầy 10 slice rồi mới tạo cube tiếp theo                                         |
| Completion            | Box đầy cùng màu, không reservation và không bị lock/unsupported/secret/group/surprise; ghi `CompletedUnits`, trả cube về pool |
| Thắng                 | `CompletedUnits == TotalUnits`                                                                                                 |
| Thua                  | Path đầy, hết pending/emitting/receiving và không khay nào nhận được màu đang có trên ray → `PuzzleSession` vào pha chậm dần `DefeatSlowdownDuration = 3 s`: session đếm bằng thời gian thực (unscaled) rồi chốt state `Failed`, còn `BoardController` tween `Time.timeScale` tuyến tính 1 → 0 trong đúng khoảng đó bằng LitMotion (scheduler `UpdateIgnoreTimeScale`). Không nhả lát mới trong pha này (`EvaluateWinOrLoss` kẹt → `TrySend` bị chặn qua `IsLosing`; `CanUseUndo`, `CanUseBooster` và input đều tắt). Pause chen giữa (`PausedState` giữ `timeScale = 0`) thì tween bị hủy và chạy lại nốt phần thời gian còn lại khi resume. Khi đã `Failed`, thời gian giữ đóng băng ở `0f` cho tới khi revive/retry/lobby. **Không còn cửa sổ 5 s chờ Undo**; chỉ tắt failure detection khi có mechanic ngoài phạm vi |
| Hoàn tác (Undo)       | Hỗ trợ hoàn tác nước đi gần nhất (thu hồi slice trên đường/ở khay đích về khay nguồn kèm animation rollback và fade in). Bị khóa khi còn slice đang chuyển tiếp giữa khay và ray (`Emitting` = bay ra ray, `Receiving` = bay vào khay) — `CanUseUndo` bật lại ngay khi không còn lát nào in-transit. Cũng bị khóa suốt pha chậm dần để thua (`IsLosing`) và sau khi đã `Failed`     |
| Hồi sinh (Revive)     | Sau khi thua, `PuzzleSession.TryRevive(slots)` cộng thêm `slots × 10` slice vào capacity và đưa state từ `Failed` về `Playing` (bỏ pha chậm dần nếu còn). GameFSM: `EndedState` → `ReviveTrigger` → `StartedState.OnEntryFromRevive` với `GameConfig.ADD_EXTRA_SLOT_FROM_REVICE`. Khác `TryAddExtraSlots`: không kiểm tra `Generation` và chấp nhận state `Failed` |
| Pause / Lifecycle     | Vòng đời và Pause do GameFSM / BoardController quản lý ngoài PuzzleSession; PuzzleSession chỉ báo trạng thái Playing/Won/Failed |
| Chưa hỗ trợ           | Speed x3, Single, `CubeData.NumLock` (khóa số cấp cube), multi/adjacent lock, linked/group, cover, surprise và port index gốc chưa được xác minh. Khóa số cấp khay (`BoxData.NumLock`) đã hỗ trợ (xem hàng Number lock) |

`Box`, `Cube`, `Slice` là nguồn trạng thái của từng actor. `PuzzleSession` (kết hợp các hệ thống con `RoadLedger`, `PathTrafficSystem`, `SliceConveyor`, `PuzzleRuleEvaluator`, `PuzzleUndoService`) giữ trạng thái chung và điều phối gameplay.

Secret được reveal khi cube trở thành trên cùng lúc bind hoặc lấy hết cube phía trên. Secret không còn là mechanic unsupported.

---

## Quy tắc tăng tốc dồn chuỗi cùng màu (Same-Color Catch-Up Boost)

Khi nhiều lát cắt cùng màu di chuyển trên đường ray và giữa chúng có khoảng cách lớn hơn `SliceSpacing`:
1. **Lát đầu chuỗi (A):** Không có leader cùng màu hoặc leader khác màu -> chạy tốc độ gốc (1.0x), KHÔNG được boost.
2. **Lát có khoảng trống thật (B, C):** Có leader trực tiếp cùng màu và chưa nối đuôi (`gap > SliceSpacing + DistanceTolerance`) -> chạy tốc độ 1.5x để đuổi leader.
3. **Không boost khi đợt còn đang nhả:** Khoảng cách giữa các lát trong một đợt được tạo bởi `ReleaseWait` (`(BatchIndex - spot) × SliceSpacing`), và công thức đó chỉ đúng khi **cả đoàn chạy đúng tốc độ gốc**. Vì vậy toàn bộ lát của một đợt (`Source` + `BatchOrder`) bị khóa boost cho tới khi lát cuối cùng nhả xong (`ReleaseWait == 0` và không còn `IsHeldOnPath`). Nếu lát đầu đợt vừa ra khỏi miệng khay đã boost 1.5x trong khi các lát sau còn đếm `ReleaseWait`, khoảng cách ngay tại miệng khay bị kéo giãn và cả đợt không bao giờ xếp đều được nữa. Nhả xong thì khóa mở và cụm mới đuổi theo như một khối cứng.
4. **Boost lan ngược qua các lát đã nối đuôi:** Lát đã nối đuôi (`gap <= SliceSpacing + DistanceTolerance`) một lát đang boost cũng boost theo. Nhờ vậy cả cụm tăng tốc như một khối cứng ngay từ tick đầu; nếu chỉ lát có gap lớn mới boost thì mỗi tick mới có thêm một lát phía sau nhận ra, khoảng cách trong cụm sẽ giãn dần (0.11 -> 0.135 -> ...) rồi co lại, nhìn như cụm giật và không đều.
5. **Giữ khoảng cách đều trong cụm:** Khi cả cụm boost, các gap bên trong cụm giữ nguyên đúng `SliceSpacing`; chỉ khoảng trống lớn phía trước cụm đóng dần. Khi lát đầu cụm chạm leader, cả cụm giảm về tốc độ gốc cùng lúc.
6. **Truyền sóng giới hạn tốc độ (Propagation):** Chạy sau khi áp dụng boost và dùng giá trị quãng đường đã boost của leader, giới hạn `_pathTravel[i] <= _leaderGap[i] + _pathTravel[leader]`, triệt tiêu hoàn toàn khả năng va chạm hay vượt qua khoảng cách an toàn.
7. **Ngắt chuỗi bởi màu khác:** Nếu giữa A (đỏ) và C (đỏ) có B (xanh), thì leader trực tiếp của C là B (khác màu) -> C KHÔNG được boost.
8. **Xử lý ray vòng (Wrap) - không đuổi nhau vô tận:** Ray luôn wrap, nên khi mọi lát trên ray đều có leader thì đồ thị leader khép kín thành một vòng và hai nhóm cùng màu sẽ cùng boost 1.5x, giữ nguyên khoảng cách và đuổi nhau vòng quanh ray mãi. Code ngắt đúng **một** link khép vòng (link có khoảng trống lớn nhất) để đồ thị thành chuỗi tuyến tính; chỉ ngắt khi vòng thực sự kín, nếu đã có lát không leader (ví dụ lát đầu đợt bị loại trừ cùng batch) thì không cắt thêm link nội bộ. Khi đã nối đuôi (`gap <= SliceSpacing + DistanceTolerance`), các lát không boost và cùng chạy ở tốc độ gốc.
9. **Hai nhóm cùng màu - nhóm ít lát hơn là bên đuổi:** Với hai nhóm cùng màu khác đợt nhả, hướng đuổi do hình học quyết định: nhóm phía sau đuổi nhóm phía trước (link khép vòng lớn nhất bị ngắt nên chỉ một phía được boost). Khi hai khoảng trống giữa hai nhóm bằng nhau (hòa), luật "nhóm ít số lượng hơn đuổi theo nhóm nhiều hơn" được dùng làm tie-break: chọn ngắt link mà nhóm được đuổi ít lát hơn. "Nhóm" ở đây là một đợt nhả (`Source` + `BatchOrder`), không phải cụm dính sát nhau.

### Danh mục test thủ công (Manual Test Checklist)
1. **Chuỗi 3 slice cùng màu cách nhau xa:** A (đầu), B (giữa), C (đuôi) cùng màu đỏ; B và C chạy 1.5x đuổi A, khoảng cách B-C không đổi khi cả hai cùng boost; B chạm A thì B về 1.0x, C tiếp tục chạy 1.5x tới khi chạm B; cả chuỗi dồn lại cách nhau đúng `SliceSpacing`.
2. **Chuỗi bị ngắt bởi slice khác màu:** A (đỏ) -> B (xanh) -> C (đỏ); C có leader trực tiếp là B (khác màu) nên chạy 1.0x (không boost dù phía trước có A đỏ).
3. **Chuỗi gồm slice đang giữ ở miệng khay (`IsHeldOnPath` / `ReleaseWait > 0`):** Lát A đang bị giữ hoặc đang đếm ngược chờ xuất phát ở miệng khay; lát B cùng màu phía sau boost 1.5x tới gần A và dừng hẳn lại đúng khoảng cách an toàn `SliceSpacing`, không vượt quá hay đè lên A.
4. **Một slice giữa chuỗi rẽ vào khay giữa lúc đang đuổi:** A, B, C cùng màu đang di chuyển; B đến khay đích và rẽ vào khay (`SliceLocation.Receiving`); lát C lập tức nhận diện A là leader trực tiếp mới và tiếp tục boost 1.5x đuổi A.
5. **Ray vòng (Wrap):** Hai lát cùng màu chạy trên ray tròn; lát sau đuổi lát trước qua điểm wrap; khi đã nối đuôi nhau thì cả hai duy trì tốc độ gốc 1.0x, không tăng tốc đuổi nhau vòng quanh ray vô tận.
6. **Hai nhóm cùng màu khác đợt nhả trên cùng ray:** Nhóm phía sau đuổi và gộp vào nhóm phía trước; lát đầu đoàn (nhóm phía trước) chạy 1.0x và không đuổi ngược lại nhóm phía sau qua điểm wrap, nên hai nhóm không đuổi nhau vòng quanh ray mãi. Khi hai khoảng trống giữa hai nhóm bằng nhau, nhóm ít lát hơn là bên đuổi.
7. **Cụm đang chạy đều tăng tốc:** Một cụm 5-10 lát cùng đợt đang xếp đều `SliceSpacing`; khi lát đầu cụm có leader cùng màu phía trước, cả cụm boost 1.5x ngay trong cùng tick và giữ nguyên khoảng cách đều bên trong cụm (không có hiện tượng lát đầu vọt lên rồi các lát sau giãn ra thành 0.11 -> 0.135 -> ...).
8. **Đợt vừa nhả khỏi miệng khay:** Khay X nhả đợt B cùng màu với lát A đang ở phía trước. Trong lúc B còn đang nhả (`ReleaseWait > 0`), mọi lát của B chạy 1.0x, không boost; khi lát cuối của B bắt đầu lăn bánh, khoảng cách giữa các lát của B đúng `SliceSpacing`; sau đó cả đợt mới boost 1.5x đuổi A như một khối cứng.
