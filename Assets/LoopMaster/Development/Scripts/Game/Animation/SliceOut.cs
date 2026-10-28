using LitMotion;
using LitMotion.Extensions;
using Sirenix.OdinInspector;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Animation
{
    public class SliceOut : MonoBehaviour
    {
        private Vector3 _startPosition;

        [Button]
        public void SliceJumpOut()
        {
            _startPosition = transform.localPosition;
            var topY = transform.localPosition.y + 1f;
            LSequence.Create()
                .Append(
                    LMotion.Create(transform.localPosition.y, transform.localPosition.y + 1f, 1f)
                        .WithEase(Ease.OutBack)
                        .BindToLocalPositionY(transform)
                    
                )
                .Append(
                    LMotion.Create(topY, transform.localPosition.y, 0.5f)
                        .WithEase(Ease.OutBack)
                        .BindToLocalPositionY(transform)
                ).Run();
        }

        [Button]
        public void SliceReturn() => transform.localPosition = _startPosition;
    }
}