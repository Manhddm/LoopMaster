using R3;
using System;
namespace Core.Shared
{
    public class ProgressReactiveProperty : ReactiveProperty<float>, IProgress<float>
    {
        public void Report(float value)
        {
            Value = value;
        }
    }
}