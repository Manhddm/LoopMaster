using System.Collections.Generic;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Development.Scripts.Game.Cubes;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    public class Box : MonoBehaviour
    {
        [SerializeField] private Transform cubeParent;
        [SerializeField] private int lockColorId;
        [HideInInspector] public List<Cube> Cubes = new List<Cube>(4);
        public Transform CubeParent => cubeParent;
        public int Id { get; private set; }
        public int Capacity { get; private set; }
        public int Count => Cubes.Count;
        public int StoredSlices { get; private set; }
        public int ReservedSlices { get; private set; }
        public int ReservedColor { get; private set; }
        public int PendingEmission { get; internal set; }
        public int EmittingSlices { get; internal set; }
        internal long EmissionOrder;
        // Số lát đã nhả ra trong đợt gửi hiện tại; dùng để xếp vị trí đáp lần lượt trên ray.
        internal int EmittedInBatch;
        internal float EmissionCooldown;
        // Độ trễ chờ sau khi lát cuối cùng ra khỏi hộp (postReleaseDelay = 0.3s).
        internal float PostReleaseCooldown;
        // Số lát đã bắt đầu nhảy vào khay trong chuỗi nhận liên tiếp hiện tại (dùng tính pitch combo).
        internal int ReceiveComboCount;
        public PathRuntime Path { get; private set; }
        public float PortDistance { get; private set; }
        public int LockColor { get => lockColorId; internal set => lockColorId = value; }
        // Số lần hoàn thành khay còn lại trước khi lớp băng vỡ (BoxNumLock). 0 = khay bình thường.
        public int NumLock { get; private set; }
        public bool IsNumLocked => NumLock > 0;
        public bool IsEnterOnly { get; private set; }
        public bool HasUnsupportedRules { get; private set; }
        public bool IsCompleted { get; private set; }
        public int CompletedColor { get; private set; }
        public bool IsLocked => LockColor != 0 || NumLock > 0;
        public bool IsEmitting => PendingEmission > 0 || EmittingSlices > 0 || PostReleaseCooldown > 0f;
        public int AvailableSlices => Capacity * Slice.PerCube - StoredSlices - ReservedSlices;
        public Cube TopCube => Count > 0 ? Cubes[Count - 1] : null;
        public BoxState State => IsCompleted ? BoxState.Completed : IsEmitting ? BoxState.OnPopup :
            ReservedSlices > 0 ? BoxState.OnPush : BoxState.Free;
        public bool CanSend => !IsLocked && !IsCompleted && !HasUnsupportedRules && !IsEnterOnly &&
            !IsEmitting && ReservedSlices == 0 && Count > 0;
        // Preserve the current color-lock behavior: lock blocks sending/completion, not receiving.
        // Number lock ngược lại: chỉ chặn nhận, khay vẫn được phép gửi cube ra băng chuyền.
        public bool CanReceive => !IsCompleted && !HasUnsupportedRules && !IsEmitting && !IsNumLocked &&
            AvailableSlices > 0;

        internal void Initialize(int id, BoxData data, PathRuntime path, float portDistance, bool groupBlocked)
        {
            ResetState();
            Id = id;
            Capacity = data.BoxType == BoxType.Long ? 6 : 4;
            if (Cubes.Capacity < Capacity) Cubes.Capacity = Capacity;
            Path = path;
            PortDistance = portDistance;
            IsEnterOnly = data.IsEnterOnly != 0;
            LockColor = data.LockColor;
            NumLock = Mathf.Max(0, data.NumLock);
            HasUnsupportedRules = groupBlocked || data.BoxType == BoxType.Single ||
                data.LimitedColor != 0 || data.IsAdjacentLocked != 0 ||
                (data.MultiColorLock != null && data.MultiColorLock.Count > 0) ||
                (data.LinkedCubes != null && data.LinkedCubes.Count > 0);
            for (int i = 0; i < Count; i++)
            {
                var cube = Cubes[i];
                cube.Attach(this, i);
                StoredSlices += cube.SliceCount;
                HasUnsupportedRules |= cube.NumLock != 0 || cube.GroupKeyId != 0 || cube.Type > 200;
            }
            RevealExposedCube();
        }

        /// <summary>
        /// Số slice có thể nhả của nhóm màu đang lộ, chỉ tính các cube trọn vẹn lọt vào <paramref name="maxSlices"/>.
        /// Cube không được nhả nửa vời: nếu cube kế tiếp không đủ chỗ thì dừng lại trước nó (cube đó không nhả slice nào).
        /// </summary>
        internal int GetEmittableGroupSize(int maxSlices, out int color)
        {
            color = 0;
            int total = 0;
            for (int i = Count - 1; i >= 0; i--)
            {
                var cube = Cubes[i];
                if (cube.IsSecret.Value || cube.IsFixed || cube.NumLock > 0 || cube.GroupKeyId != 0 || cube.Type > 200) break;
                if (color == 0) color = cube.ColorId;
                if (cube.ColorId != color) break;
                // Chỉ nhả khi trọn cube lọt vào chỗ còn trống.
                if (cube.SliceCount > maxSlices - total) break;
                total += cube.SliceCount;
            }
            return total;
        }

        internal bool CanReceiveColor(int color)
        {
            if (!CanReceive || (TopCube != null && TopCube.IsSecret.Value)) return false;
            int receivingColor = ReservedSlices > 0 ? ReservedColor : TopCube != null ? TopCube.ColorId : 0;
            return receivingColor == 0 || receivingColor == color;
        }

        internal int ReserveSlice(int color)
        {
            int slot = StoredSlices + ReservedSlices;
            ReservedSlices++;
            ReservedColor = color;
            ReceiveComboCount++;
            return slot;
        }

        internal Cube PopSlice()
        {
            var cube = TopCube;
            cube.SetSliceCount(cube.SliceCount - 1);
            StoredSlices--;
            PendingEmission--;
            EmittingSlices++;
            if (cube.SliceCount > 0) return null;
            Cubes.RemoveAt(Count - 1);
            RevealExposedCube();
            return cube;
        }

        private static readonly List<Cube> SwapBuffer = new List<Cube>(3);

        public bool CanSwap
        {
            get
            {
                // Box phải đang rảnh, không bị khóa rule đặc biệt (kể cả số/băng) và có từ 2 cube trở lên
                if (IsLocked || IsNumLocked || IsCompleted || IsEmitting || ReservedSlices > 0 ||
                    HasUnsupportedRules || Count <= 1)
                    return false;

                // Không đảo nếu TopCube đang bị lẻ lát (chưa đủ 10 lát) để tránh lệch vị trí đáy
                if (TopCube != null && TopCube.SliceCount != Slice.PerCube)
                    return false;

                int firstColor = Cubes[0].ColorId;
                bool hasDifferentColor = false;

                for (int i = 0; i < Count; i++)
                {
                    var cube = Cubes[i];
                    if (cube.IsFixed || cube.NumLock > 0 || cube.GroupKeyId != 0 || cube.Type > 200)
                        return false;

                    if (cube.ColorId != firstColor)
                        hasDifferentColor = true;
                }

                // Chi tiết 2: Có từ 2 cube trở lên nhưng đồng màu thì bỏ qua
                return hasDifferentColor;
            }
        }

        public bool CanShuffle => CanSwap;

        internal bool TrySwapCubes()
        {
            if (!CanSwap) return false;

            // Chia nguyên lấy số lượng bên trên: 4 -> 2, 3 -> 1, 2 -> 1, 6 -> 3
            int topCount = Count / 2;
            int splitIndex = Count - topCount;

            SwapBuffer.Clear();
            for (int i = splitIndex; i < Count; i++)
                SwapBuffer.Add(Cubes[i]);

            // Đưa cụm bên trên xuống đáy box (index 0), giữ nguyên trạng thái các cube
            Cubes.RemoveRange(splitIndex, topCount);
            Cubes.InsertRange(0, SwapBuffer);
            SwapBuffer.Clear();

            // Cập nhật lại SlotIndex và vị trí 3D cho từng cube
            // Cụm trên rẽ sang sườn trái, cụm dưới sang sườn phải như bản gốc Box::PlayCubeShuffle.
            for (int i = 0; i < Count; i++)
                Cubes[i].UpdateSlotAfterSwap(i, animate: true, isLeft: i < topCount);

            // Chi tiết 1: Chỉ khi nào đảo Secret lên vị trí TopCube (Count - 1) thì mới mở
            RevealExposedCube();
            return true;
        }
        

        private void RevealExposedCube()
        {
            if (TopCube != null) TopCube.IsSecret.Value = false;
        }

        internal void AddReceivingCube(Cube cube)
        {
            cube.Attach(this, Count);
            cube.SetSliceCount(0);
            Cubes.Add(cube);
        }

        internal void CommitSlice()
        {
            TopCube.SetSliceCount(TopCube.SliceCount + 1);
            StoredSlices++;
            ReservedSlices--;
            if (ReservedSlices == 0)
            {
                ReservedColor = 0;
                ReceiveComboCount = 0;
            }
        }

        /// <summary>
        /// Hủy số lượng lát đang chờ phát ra (PendingEmission) khi Undo.
        /// </summary>
        internal int CancelPendingEmission()
        {
            int cancelled = PendingEmission;
            PendingEmission = 0;
            PostReleaseCooldown = 0;
            return cancelled;
        }

        /// <summary>
        /// Giảm một lát đang ở trạng thái Emitting khi Slice trên ray bị thu hồi bởi Undo.
        /// </summary>
        internal void CancelEmittingSlice()
        {
            if (EmittingSlices > 0)
                EmittingSlices--;
            if (EmittingSlices == 0)
                PostReleaseCooldown = 0;
        }

        /// <summary>
        /// Hủy đặt chỗ (Reserve) cho 1 lát đang bay vào (Receiving) nhưng bị Undo thu hồi.
        /// </summary>
        internal void CancelReservedSlice()
        {
            if (ReservedSlices > 0)
            {
                ReservedSlices--;
                if (ReservedSlices == 0)
                {
                    ReservedColor = 0;
                    ReceiveComboCount = 0;
                }
            }
        }

        /// <summary>
        /// Thu hồi một số lượng lát đã Commit vào khay đích (Khay B).
        /// Trả về danh sách các Cube bị rút cạn (SliceCount == 0) để trả về Pool.
        /// </summary>
        internal void RemoveCommittedSlices(int slicesToRemove, List<Cube> emptiedCubes)
        {
            while (slicesToRemove > 0 && Count > 0)
            {
                var top = TopCube;
                int take = Mathf.Min(slicesToRemove, top.SliceCount);
                top.SetSliceCount(top.SliceCount - take);
                StoredSlices -= take;
                slicesToRemove -= take;

                if (top.SliceCount <= 0)
                {
                    Cubes.RemoveAt(Count - 1);
                    emptiedCubes.Add(top);
                }
            }
            if (ReservedSlices == 0)
            {
                ReservedColor = 0;
                ReceiveComboCount = 0;
            }
        }

        /// <summary>
        /// Thu hồi các lát chưa kịp nhả còn nằm trong Khay A vượt quá RemainingSlicesAfterSend khi Undo.
        /// </summary>
        internal void RemoveUnemittedSlices(int remainingSlicesAfterSend, List<Cube> emptiedCubes)
        {
            while (StoredSlices > remainingSlicesAfterSend && Count > 0)
            {
                var top = TopCube;
                int excess = StoredSlices - remainingSlicesAfterSend;
                int take = Mathf.Min(excess, top.SliceCount);
                top.SetSliceCount(top.SliceCount - take);
                StoredSlices -= take;

                if (top.SliceCount <= 0)
                {
                    Cubes.RemoveAt(Count - 1);
                    emptiedCubes.Add(top);
                }
            }
        }

        /// <summary>
        /// Khôi phục lại 1 Cube vào đỉnh Khay A khi Undo.
        /// Cube bên dưới giữ nguyên trạng thái (không che lại Secret).
        /// </summary>
        internal void RestoreCubeFromUndo(Cube cube, int sliceCount)
        {
            int slotIndex = Count;
            Cubes.Add(cube);
            cube.Attach(this, slotIndex);
            cube.SetSliceCount(sliceCount);
            StoredSlices += sliceCount;
        }

        internal bool TryComplete()
        {
            if (IsLocked || IsCompleted || IsEmitting || HasUnsupportedRules || ReservedSlices > 0 ||
                StoredSlices != Capacity * Slice.PerCube || Count == 0) return false;
            int color = Cubes[0].ColorId;
            for (int i = 0; i < Count; i++)
            {
                var cube = Cubes[i];
                if (cube.ColorId != color || cube.IsSecret.Value || cube.NumLock > 0 ||
                    cube.GroupKeyId != 0 || cube.Type > 200) return false;
            }
            IsCompleted = true;
            CompletedColor = color;
            return true;
        }

        /// <summary>
        /// Giảm chỉ số khóa của khay số (BoxNumLock) khi một khay bất kỳ hoàn thành.
        /// Trả về true khi chỉ số vừa chạm 0 (lớp băng vỡ).
        /// </summary>
        internal bool ConsumeNumLock()
        {
            if (NumLock <= 0) return false;
            NumLock--;
            return NumLock == 0;
        }

        internal void ReleaseCubes()
        {
            for (int i = Count - 1; i >= 0; i--) Cubes[i].ReturnToPool();
            Cubes.Clear();
            StoredSlices = 0;
        }

        internal void ResetState()
        {
            transform.localScale = Vector3.one;
            StoredSlices = ReservedSlices = ReservedColor = PendingEmission = EmittingSlices = CompletedColor = 0;
            EmissionOrder = 0;
            EmittedInBatch = 0;
            EmissionCooldown = 0;
            PostReleaseCooldown = 0;
            ReceiveComboCount = 0;
            Path = null;
            PortDistance = 0;
            LockColor = 0;
            NumLock = 0;
            IsCompleted = IsEnterOnly = HasUnsupportedRules = false;
            Id = -1;
            Capacity = 0;
        }
    }

    public enum BoxState { Free, OnPopup, OnPush, OnUnlocking, Completed }
}
