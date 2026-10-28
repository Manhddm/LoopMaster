using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Util;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.Factory.Box
{
    public class BoxLockFactory : IBoxLockFactory
    {
        private readonly IObjectResolver _resolver;
        private readonly BoxLock _boxLockPrefab;
        private readonly ColorLockAsset _colorLockAsset;
        public BoxLockFactory(IObjectResolver resolver,BoxLock boxLockPrefab, ColorLockAsset colorLockAsset)
        {
            _resolver = resolver;
            _boxLockPrefab = boxLockPrefab;
            _colorLockAsset = colorLockAsset;
        }
        public BoxLock Create(Vector3 position, Vector3 rotation, int colorId)
        {
            var material = _colorLockAsset.GetMaterial(colorId);
            var boxLock = _resolver.Instantiate(_boxLockPrefab);
            boxLock.ColorId = colorId;
            boxLock.SetMaterialLock(material);
            boxLock.transform.position = position;
            if (rotation.y > 90f || rotation.y < -90f)
            {
                rotation.y += 180f;
            }
            boxLock.transform.eulerAngles = rotation;
            return boxLock;
        }
    }
}