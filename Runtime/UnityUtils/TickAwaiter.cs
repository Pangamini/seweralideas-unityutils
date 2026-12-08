#nullable enable
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;
using UnityEngine.Pool;

namespace SeweralIdeas.UnityUtils
{
    /// <summary>
    /// The waits of <see cref="Awaitable"/> for a loop. Passing a token to them registers on it every time, which allocates;
    /// this registers once, and cancels the wait in progress just as immediately.
    /// <code>
    /// using TickAwaiter ticks = TickAwaiter.Get(ct);
    /// while(...)
    ///     await ticks.NextFrameAsync();
    /// </code>
    /// One wait at a time, each awaited right away. Disposing gives it back to a pool: dispose once, and don't use it after.
    /// </summary>
    public sealed class TickAwaiter : IDisposable
    {
        private static readonly Action<object> s_cancel = static state => ((TickAwaiter)state)._current?.Cancel();

        // Only while it is being awaited: Unity pools the awaitables, so a completed one may be someone else's by now
        private Awaitable?                    _current;
        private CancellationToken             _token;
        private CancellationTokenRegistration _registration;

        public static TickAwaiter Get(CancellationToken ct)
        {
            TickAwaiter ticks = GenericPool<TickAwaiter>.Get();
            ticks._token        = ct;
            ticks._registration = ct.Register(s_cancel, ticks);
            return ticks;
        }

        public void Dispose()
        {
            _registration.Dispose();
            _registration = default;
            _token        = default;
            _current      = null;
            GenericPool<TickAwaiter>.Release(this);
        }

        public Wait NextFrameAsync()
        {
            _token.ThrowIfCancellationRequested();
            // ReSharper disable once MethodSupportsCancellation
            return Begin(Awaitable.NextFrameAsync());
        }

        public Wait FixedUpdateAsync()
        {
            _token.ThrowIfCancellationRequested();
            // ReSharper disable once MethodSupportsCancellation
            return Begin(Awaitable.FixedUpdateAsync());
        }

        public Wait WaitForSecondsAsync(float seconds)
        {
            _token.ThrowIfCancellationRequested();
            // ReSharper disable once MethodSupportsCancellation
            return Begin(Awaitable.WaitForSecondsAsync(seconds));
        }

        private Wait Begin(Awaitable awaitable)
        {
            _current = awaitable;
            return new Wait(this, awaitable.GetAwaiter());
        }

        public readonly struct Wait : INotifyCompletion
        {
            private readonly TickAwaiter       _owner;
            private readonly Awaitable.Awaiter _awaiter;

            internal Wait(TickAwaiter owner, Awaitable.Awaiter awaiter)
            {
                _owner   = owner;
                _awaiter = awaiter;
            }

            public Wait GetAwaiter() => this;
            public bool IsCompleted => _awaiter.IsCompleted;
            public void OnCompleted(Action continuation) => _awaiter.OnCompleted(continuation);

            public void GetResult()
            {
                _owner._current = null;
                _awaiter.GetResult();
            }
        }
    }
}
