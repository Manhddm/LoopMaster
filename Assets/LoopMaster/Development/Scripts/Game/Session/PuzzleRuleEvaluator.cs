using System;
using System.Collections.Generic;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Command;
using UnityEngine;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.Session
{
    /// <summary>
    /// Đánh giá các quy tắc trò chơi, trạng thái hoàn thành khay, mở khóa màu,
    /// bảo toàn đơn vị lát cắt và phán quyết điều kiện Thắng/Thua.
    /// </summary>
    public sealed class PuzzleRuleEvaluator
    {
        private bool _checkingCompletion;

        public int TotalUnits { get; private set; }
        public int CompletedUnits { get; private set; }
        public int CompletedBoxes { get; private set; }
        public bool HasUnsupportedRules { get; private set; }

        public void Initialize(int totalUnits, bool hasUnsupportedRules)
        {
            TotalUnits = totalUnits;
            CompletedUnits = 0;
            CompletedBoxes = 0;
            HasUnsupportedRules = hasUnsupportedRules;
            _checkingCompletion = false;
        }

        public void Reset()
        {
            TotalUnits = 0;
            CompletedUnits = 0;
            CompletedBoxes = 0;
            HasUnsupportedRules = false;
            _checkingCompletion = false;
        }

        public void CompleteBoxesThatAreReady(Box box, IReadOnlyList<Box> boxes, ICommandPublisher publisher)
        {
            if (_checkingCompletion) return;
            _checkingCompletion = true;
            try
            {
                if (box != null && !TryCompleteFullSingleColorBox(box, boxes, publisher)) return;
                // Hoàn thành một màu có thể mở khóa khay khác đã đầy; duyệt tiếp mà không gọi đệ quy.
                bool changed;
                do
                {
                    changed = false;
                    for (int i = 0; i < boxes.Count; i++)
                        changed |= TryCompleteFullSingleColorBox(boxes[i], boxes, publisher);
                } while (changed);
            }
            finally { _checkingCompletion = false; }
        }

        private bool TryCompleteFullSingleColorBox(Box box, IReadOnlyList<Box> boxes, ICommandPublisher publisher)
        {
            // Chỉ khay đầy một màu mới hoàn thành; ghi tiến độ trước khi phát hiệu ứng.
            if (!box.TryComplete()) return false;
            var command = new DoneBoxCommand
            {
                Box = box,
                Position = new Vector3(box.transform.position.x, box.TopCube.transform.position.y, box.transform.position.z),
                Rotation = box.transform.rotation
            };
            CompletedBoxes++;
            CompletedUnits += box.StoredSlices;
            // Mỗi khay hoàn thành làm mọi khay số (BoxNumLock) giảm 1 điểm; về 0 thì vỡ băng.
            for (int i = 0; i < boxes.Count; i++)
                boxes[i]?.ConsumeNumLock();
            box.ReleaseCubes();
            UnlockBoxesWithColor(box.CompletedColor, boxes);
            // Lỗi hiệu ứng không được đảo ngược tiến độ hoặc thao tác mở khóa.
            if (publisher != null)
            {
                try { publisher.Publish(command); }
                catch (Exception error) { Debug.LogException(error); }
            }
            return true;
        }

        public void UnlockBoxesWithColor(int colorId, IReadOnlyList<Box> boxes)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                if (box.LockColor == colorId)
                    box.LockColor = 0;
            }
        }

        /// <summary>
        /// Đánh giá thắng/thua. Trả về <c>true</c> khi đường ray đã kẹt cứng (thua).
        /// Người gọi chịu trách nhiệm chạy pha chậm dần rồi mới chốt state <see cref="PuzzleState.Failed"/>.
        /// </summary>
        public bool EvaluateWinOrLoss(
            IReadOnlyList<Box> boxes,
            IReadOnlyList<Slice> slices,
            RoadLedger road,
            PuzzleState currentState,
            Action<PuzzleState> onStateChange)
        {
            if (currentState != PuzzleState.Playing) return false;

            if (CompletedUnits == TotalUnits)
            {
                onStateChange?.Invoke(PuzzleState.Won);
                return false;
            }

            if (HasUnsupportedRules) return false;

            // Đợi các lát đang phát/đang nhận xong rồi mới xét kẹt, vì chúng còn có thể mở chỗ.
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].IsEmitting) return false;
            }

            for (int i = 0; i < slices.Count; i++)
            {
                if (slices[i].Location == SliceLocation.Receiving) return false;
            }

            // Điều kiện kẹt: đường ray đầy và không khay nào nhận được
            if (road.RoadOccupied.Value < road.RoadCapacity || road.RoadReserved > 0) return false;

            for (int i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                if (slice.Location != SliceLocation.OnPath) continue;
                for (int b = 0; b < boxes.Count; b++)
                {
                    if (boxes[b].Path == slice.Path && boxes[b].CanReceiveColor(slice.ColorId))
                        return false;
                }
            }

            return true;
        }
    }
}
