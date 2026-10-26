using LoopMaster.Development.Scripts.Game.Boxs;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.Factory.Box
{
    public class BoxNumLockFactory : IBoxNumLockFactory
    {
        private readonly IObjectResolver _resolver;
        private readonly BoxNumLock _boxNumLockPrefab;

        public BoxNumLockFactory(IObjectResolver resolver, BoxNumLock boxNumLockPrefab)
        {
            _resolver = resolver;
            _boxNumLockPrefab = boxNumLockPrefab;
        }

        public BoxNumLock Create(Transform parent, Camera camera, Vector3 localPosition, Vector3 rotation, int boxId, int count)
        {
            var boxNumLock = _resolver.Instantiate(_boxNumLockPrefab, parent);
            boxNumLock.Bind(boxId, count);
            // Overlay phủ đúng lên khay nên dùng cùng pose với box (generated map giữ nguyên rotation level).
            boxNumLock.transform.localPosition = localPosition;
            boxNumLock.transform.localEulerAngles = rotation;
            boxNumLock.Canvas.worldCamera = camera;
            return boxNumLock;
        }
    }
}
