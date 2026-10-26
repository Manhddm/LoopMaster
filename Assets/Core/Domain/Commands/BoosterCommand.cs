using Core.Domain.Booster;
using VitalRouter;

namespace Core.Domain.Commands
{
    public struct ToggleBoosterCommand : ICommand
    {
        public BoosterType Type;
    }

    public struct CancelBoosterCommand : ICommand
    {
        public BoosterType Type;
    }

    /// <summary>
    /// Báo UI trạng thái đang/đã kết thúc chọn khay cho booster Swap/Shuffle
    /// để GameplayScreen bật/tắt ShuffleMask (màn tối + nút X).
    /// </summary>
    public struct SwapSelectionCommand : ICommand
    {
        public bool Active;
    }
}
