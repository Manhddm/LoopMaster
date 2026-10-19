using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine.UI;

namespace Core.Utility
{
    public static class UnityUIExtension
    {
        public static IDisposable SubscribeToCommand(this Button button, ReactiveCommand<Unit> command)
        {
            return button.OnClickAsObservable().Subscribe(command, static (x, target) => target.Execute(x));
        }

        public static IDisposable SubscribeToCommand<T>(this Button button, ReactiveCommand<T> command,
            Func<T> selector)
        {
            return button.OnClickAsObservable()
                .Subscribe((command, selector),
                    static (x, state) => state.command.Execute(state.selector()));
        }

        public static IDisposable SubscribeToCommand<T>(this Observable<T> source, ReactiveCommand<T> command)
        {
            return source.Subscribe(command, static (x, target) => target.Execute(x));
        }

        public static IDisposable SubscribeToReactiveProperty<T>(this Observable<T> source,
            ReactiveProperty<T> property)
        {
            return source.Subscribe(property, static (x, target) => target.Value = x);
        }
        public static IDisposable SubscribeToThrottleCommand(this Button button, ReactiveCommand<Unit> command)
        {
            return button.OnClickAsObservable()
                .ThrottleFirst(TimeSpan.FromSeconds(0.5f), UnityTimeProvider.UpdateIgnoreTimeScale)
                .Subscribe(command, static (x, target) => target.Execute(x));
        }


        public static IDisposable SubscribeToThrottleCommand<T>(this Observable<T> source, ReactiveCommand<T> command)
        {
            return source
                .ThrottleFirst(TimeSpan.FromSeconds(0.5f), UnityTimeProvider.UpdateIgnoreTimeScale)
                .Subscribe(command, static (x, target) => target.Execute(x));
        }
        public static UniTask<T> ToNextValueUniTask<T>(this Observable<T> source, CancellationToken token = default)
        {
            return source.AsSystemObservable().ToUniTask(true, token);
        }
    }
}