using System;
using R3;

namespace Core.Utility
{
    public class ProgressReactiveProperty : ReactiveProperty<float>, IProgress<float>
    {
        public void Report(float value)
        {
            Value = value;
        }
    }
}