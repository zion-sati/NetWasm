// Portions derived from dotnet/runtime System.Private.CoreLib at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Delegate |
        AttributeTargets.Enum | AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class AsyncMethodBuilderAttribute : Attribute
    {
        public AsyncMethodBuilderAttribute(Type builderType)
        {
            BuilderType = builderType;
        }

        public Type BuilderType { get; }
    }

    public readonly struct YieldAwaitable
    {
        public YieldAwaiter GetAwaiter() => new();

        public readonly struct YieldAwaiter : ICriticalNotifyCompletion, INotifyCompletion
        {
            public bool IsCompleted => false;

            public void OnCompleted(Action continuation) =>
                global::System.Threading.Tasks.Task.QueueYieldContinuation(
                    continuation,
                    flowExecutionContext: true);

            public void UnsafeOnCompleted(Action continuation) =>
                global::System.Threading.Tasks.Task.QueueYieldContinuation(
                    continuation,
                    flowExecutionContext: false);

            public void GetResult()
            {
            }
        }
    }

    public interface INotifyCompletion
    {
        void OnCompleted(Action continuation);
    }

    public interface ICriticalNotifyCompletion : INotifyCompletion
    {
        void UnsafeOnCompleted(Action continuation);
    }

    public interface IAsyncStateMachine
    {
        void MoveNext();
        void SetStateMachine(IAsyncStateMachine stateMachine);
    }

    internal static class AsyncMethodBuilderCore
    {
        internal static void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            var previousExecutionContext =
                Threading.ExecutionContext.CaptureForRestore(
                    out var previousFlowControlToken);
            var previousSynchronizationContext =
                Threading.SynchronizationContext.Current;
            try
            {
                stateMachine.MoveNext();
            }
            finally
            {
                if (!ReferenceEquals(
                    previousSynchronizationContext,
                    Threading.SynchronizationContext.Current))
                {
                    Threading.SynchronizationContext.RestoreCurrent(
                        previousSynchronizationContext);
                }
                Threading.ExecutionContext.Restore(
                    previousExecutionContext,
                    previousFlowControlToken);
            }
        }
    }

    // As upstream's GetStateMachineBox: at an async method's first suspension its state machine moves into a box, a task
    // that runs MoveNext in the ExecutionContext captured at each suspension, and every later suspension of the same call
    // reuses the box and its MoveNext delegate, so a call allocates one box however often it suspends. Task and ValueTask
    // builders return the box as their task; the async void and async iterator builders keep it only to resume.
    // The helpers stay out of line: each instantiation has one caller, the state machine's MoveNext, which would
    // otherwise take in the box's allocation and copy and pay for them on its path that does not suspend.
    internal static class AsyncStateMachineBox
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Action MoveNextAction<TStateMachine>(
            ref Threading.Tasks.Task? box,
            ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            if (box is AsyncStateMachineTask<TStateMachine> existing)
            {
                existing.UpdateExecutionContext();
                return existing.MoveNextAction;
            }

            if (box is null)
            {
                var created = new AsyncStateMachineTask<TStateMachine>();
                // Stored before the copy, so the boxed state machine's builder already holds its box.
                box = created;
                created.Initialize(ref stateMachine);
                return created.MoveNextAction;
            }

            // The builder's task existed before the first suspension (its Task was read early): resume a copy.
            return new AsyncStateMachineContinuation(stateMachine).MoveNext;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Action MoveNextAction<TResult, TStateMachine>(
            ref Threading.Tasks.Task<TResult>? box,
            ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine
        {
            if (box is AsyncStateMachineTask<TResult, TStateMachine> existing)
            {
                existing.UpdateExecutionContext();
                return existing.MoveNextAction;
            }

            if (box is null)
            {
                var created = new AsyncStateMachineTask<TResult, TStateMachine>();
                box = created;
                created.Initialize(ref stateMachine);
                return created.MoveNextAction;
            }

            return new AsyncStateMachineContinuation(stateMachine).MoveNext;
        }
    }

    internal sealed class AsyncStateMachineContinuation
    {
        private readonly IAsyncStateMachine _stateMachine;
        private readonly Threading.ExecutionContext? _executionContext;

        internal AsyncStateMachineContinuation(IAsyncStateMachine stateMachine)
        {
            _stateMachine = stateMachine;
            _executionContext = Threading.ExecutionContext.Capture();
        }

        internal void MoveNext()
        {
            if (_executionContext is null)
            {
                _stateMachine.MoveNext();
                return;
            }

            Threading.ExecutionContext.Run(
                _executionContext,
                static state => ((IAsyncStateMachine)state!).MoveNext(),
                _stateMachine);
        }
    }

    internal sealed class AsyncStateMachineTask<TStateMachine> :
        Threading.Tasks.Task
        where TStateMachine : IAsyncStateMachine
    {
        private readonly Action _moveNextAction;
        private Threading.ExecutionContext? _executionContext;
        private TStateMachine _stateMachine = default!;

        internal AsyncStateMachineTask()
        {
            _moveNextAction = MoveNext;
        }

        internal Action MoveNextAction => _moveNextAction;

        internal void Initialize(ref TStateMachine stateMachine)
        {
            _stateMachine = stateMachine;
            UpdateExecutionContext();
        }

        internal void UpdateExecutionContext() =>
            _executionContext = Threading.ExecutionContext.Capture();

        // As upstream's AsyncStateMachineBox.MoveNext: a state machine catches what its body throws, so the box clears
        // its state after the call when the method has completed, with no protected region around it.
        private void MoveNext()
        {
            var executionContext = _executionContext;
            if (executionContext is null)
            {
                _stateMachine.MoveNext();
            }
            else
            {
                Threading.ExecutionContext.Run(
                    executionContext,
                    static state =>
                        ((AsyncStateMachineTask<TStateMachine>)state!)
                            ._stateMachine.MoveNext(),
                    this);
            }

            if (IsCompleted)
            {
                _stateMachine = default!;
                _executionContext = null;
            }
        }
    }

    internal sealed class AsyncStateMachineTask<TResult, TStateMachine> :
        Threading.Tasks.Task<TResult>
        where TStateMachine : IAsyncStateMachine
    {
        private readonly Action _moveNextAction;
        private Threading.ExecutionContext? _executionContext;
        private TStateMachine _stateMachine = default!;

        internal AsyncStateMachineTask()
        {
            _moveNextAction = MoveNext;
        }

        internal Action MoveNextAction => _moveNextAction;

        internal void Initialize(ref TStateMachine stateMachine)
        {
            _stateMachine = stateMachine;
            UpdateExecutionContext();
        }

        internal void UpdateExecutionContext() =>
            _executionContext = Threading.ExecutionContext.Capture();

        // As upstream's AsyncStateMachineBox.MoveNext: a state machine catches what its body throws, so the box clears
        // its state after the call when the method has completed, with no protected region around it.
        private void MoveNext()
        {
            var executionContext = _executionContext;
            if (executionContext is null)
            {
                _stateMachine.MoveNext();
            }
            else
            {
                Threading.ExecutionContext.Run(
                    executionContext,
                    static state =>
                        ((AsyncStateMachineTask<TResult, TStateMachine>)state!)
                            ._stateMachine.MoveNext(),
                    this);
            }

            if (IsCompleted)
            {
                _stateMachine = default!;
                _executionContext = null;
            }
        }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class AsyncStateMachineAttribute : StateMachineAttribute
    {
        public AsyncStateMachineAttribute(Type stateMachineType)
            : base(stateMachineType)
        {
        }
    }

    public struct AsyncTaskMethodBuilder
    {
        private Threading.Tasks.Task? _task;

        public static AsyncTaskMethodBuilder Create() => default;

        public Threading.Tasks.Task Task
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _task ?? InitializeTaskAsPromise();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncMethodBuilderCore.Start(ref stateMachine);

        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
            ArgumentNullException.ThrowIfNull(stateMachine);
        }

        public void SetResult()
        {
            if (_task is null)
            {
                _task = Threading.Tasks.Task.CompletedTask;
                return;
            }

            _task.SetResult();
        }

        public void SetException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            var task = EnsureTask();
            if (exception is OperationCanceledException)
            {
                task.SetCanceled(exception);
            }
            else
            {
                task.SetException(exception);
            }
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.OnCompleted(GetCompletionAction(ref stateMachine));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.UnsafeOnCompleted(GetCompletionAction(ref stateMachine));
        }

        private Threading.Tasks.Task EnsureTask() => _task ?? InitializeTaskAsPromise();

        // As upstream: the task made when it is asked for before the method completes or suspends, out of line so the
        // Task property inlines.
        private Threading.Tasks.Task InitializeTaskAsPromise() => _task = new Threading.Tasks.Task();

        private Action GetCompletionAction<TStateMachine>(
            ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncStateMachineBox.MoveNextAction(ref _task, ref stateMachine);
    }

    public struct AsyncVoidMethodBuilder
    {
        private Threading.SynchronizationContext? _synchronizationContext;
        // The state machine's box once it has suspended (see AsyncStateMachineBox); completed with the method, as
        // upstream's builder completes its task, so the box lets go of the state machine.
        private Threading.Tasks.Task? _box;

        public static AsyncVoidMethodBuilder Create()
        {
            var synchronizationContext = Threading.SynchronizationContext.Current;
            synchronizationContext?.OperationStarted();
            return new AsyncVoidMethodBuilder
            {
                _synchronizationContext = synchronizationContext,
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncMethodBuilderCore.Start(ref stateMachine);

        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
        }

        public void SetResult()
        {
            _box?.TrySetResult();
            _synchronizationContext?.OperationCompleted();
        }

        public void SetException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            _box?.TrySetResult();
            var synchronizationContext = _synchronizationContext;
            if (synchronizationContext is not null)
            {
                try
                {
                    synchronizationContext.Post(
                        static state => throw (Exception)state!,
                        exception);
                }
                finally
                {
                    synchronizationContext.OperationCompleted();
                }
                return;
            }

            Runtime.InteropServices.PlatformServices.Scheduler.Post(
                () => throw exception);
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.OnCompleted(AsyncStateMachineBox.MoveNextAction(ref _box, ref stateMachine));
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.UnsafeOnCompleted(AsyncStateMachineBox.MoveNextAction(ref _box, ref stateMachine));
        }
    }

    public struct AsyncTaskMethodBuilder<T>
    {
        private Threading.Tasks.Task<T>? _task;

        public static AsyncTaskMethodBuilder<T> Create() => default;

        public Threading.Tasks.Task<T> Task
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _task ?? InitializeTaskAsPromise();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncMethodBuilderCore.Start(ref stateMachine);

        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
            ArgumentNullException.ThrowIfNull(stateMachine);
        }

        public void SetResult(T result)
        {
            if (_task is null)
            {
                _task = Threading.Tasks.Task.FromResult(result);
                return;
            }

            _task.SetResult(result);
        }

        public void SetException(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            var task = EnsureTask();
            if (exception is OperationCanceledException)
            {
                task.SetCanceled(exception);
            }
            else
            {
                task.SetException(exception);
            }
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.OnCompleted(GetCompletionAction(ref stateMachine));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.UnsafeOnCompleted(GetCompletionAction(ref stateMachine));
        }

        private Threading.Tasks.Task<T> EnsureTask() => _task ?? InitializeTaskAsPromise();

        // As upstream: the task made when it is asked for before the method completes or suspends, out of line so the
        // Task property inlines.
        private Threading.Tasks.Task<T> InitializeTaskAsPromise() => _task = new Threading.Tasks.Task<T>();

        private Action GetCompletionAction<TStateMachine>(
            ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncStateMachineBox.MoveNextAction(ref _task, ref stateMachine);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public struct AsyncValueTaskMethodBuilder
    {
        private Threading.Tasks.Task? _task;
        private bool _completed;

        public static AsyncValueTaskMethodBuilder Create() => new();

        public Threading.Tasks.ValueTask Task => _task == null
            ? default
            : new(_task);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncMethodBuilderCore.Start(ref stateMachine);

        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
        }

        public void SetResult()
        {
            if (_task == null)
            {
                _completed = true;
                return;
            }
            _task.SetResult();
        }

        public void SetException(Exception exception)
        {
            EnsureTask();
            if (exception is OperationCanceledException)
            {
                _task!.SetCanceled(exception);
            }
            else
            {
                _task!.SetException(exception);
            }
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.OnCompleted(AsyncStateMachineBox.MoveNextAction(ref _task, ref stateMachine));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.UnsafeOnCompleted(AsyncStateMachineBox.MoveNextAction(ref _task, ref stateMachine));
        }

        private void EnsureTask()
        {
            if (_task != null)
            {
                return;
            }
            _task = new Threading.Tasks.Task();
            if (_completed)
            {
                _task.SetResult();
            }
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public struct AsyncValueTaskMethodBuilder<T>
    {
        private Threading.Tasks.Task<T>? _task;
        private T _result;
        private bool _completed;

        public static AsyncValueTaskMethodBuilder<T> Create() => new();

        public Threading.Tasks.ValueTask<T> Task => _task == null
            ? new(_result)
            : new(_task);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncMethodBuilderCore.Start(ref stateMachine);

        public void SetStateMachine(IAsyncStateMachine stateMachine)
        {
        }

        public void SetResult(T result)
        {
            if (_task == null)
            {
                _result = result;
                _completed = true;
                return;
            }
            _task.SetResult(result);
        }

        public void SetException(Exception exception)
        {
            EnsureTask();
            if (exception is OperationCanceledException)
            {
                _task!.SetCanceled(exception);
            }
            else
            {
                _task!.SetException(exception);
            }
        }

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.OnCompleted(AsyncStateMachineBox.MoveNextAction(ref _task, ref stateMachine));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.UnsafeOnCompleted(AsyncStateMachineBox.MoveNextAction(ref _task, ref stateMachine));
        }

        private void EnsureTask()
        {
            if (_task != null)
            {
                return;
            }
            _task = new Threading.Tasks.Task<T>();
            if (_completed)
            {
                _task.SetResult(_result);
            }
        }
    }

    // The pooling builders retain the public compiler contract on a reactor
    // target. There are no worker threads to pool; they delegate to the same
    // single-task completion path as the ordinary ValueTask builders.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public struct PoolingAsyncValueTaskMethodBuilder
    {
        private AsyncValueTaskMethodBuilder _builder;

        public static PoolingAsyncValueTaskMethodBuilder Create() => new();
        public Threading.Tasks.ValueTask Task => _builder.Task;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine => _builder.Start(ref stateMachine);
        public void SetStateMachine(IAsyncStateMachine stateMachine) => _builder.SetStateMachine(stateMachine);
        public void SetResult() => _builder.SetResult();
        public void SetException(Exception exception) => _builder.SetException(exception);
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            _builder.AwaitOnCompleted(ref awaiter, ref stateMachine);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            _builder.AwaitUnsafeOnCompleted(ref awaiter, ref stateMachine);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public struct PoolingAsyncValueTaskMethodBuilder<T>
    {
        private AsyncValueTaskMethodBuilder<T> _builder;

        public static PoolingAsyncValueTaskMethodBuilder<T> Create() => new();
        public Threading.Tasks.ValueTask<T> Task => _builder.Task;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Start<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine => _builder.Start(ref stateMachine);
        public void SetStateMachine(IAsyncStateMachine stateMachine) => _builder.SetStateMachine(stateMachine);
        public void SetResult(T result) => _builder.SetResult(result);
        public void SetException(Exception exception) => _builder.SetException(exception);
        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            _builder.AwaitOnCompleted(ref awaiter, ref stateMachine);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine =>
            _builder.AwaitUnsafeOnCompleted(ref awaiter, ref stateMachine);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public struct AsyncIteratorMethodBuilder
    {
        // The iterator's box once it has suspended (see AsyncStateMachineBox), reused by every later MoveNextAsync;
        // Complete completes it, as upstream's builder completes its task.
        private Threading.Tasks.Task? _box;

        public static AsyncIteratorMethodBuilder Create() => new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void MoveNext<TStateMachine>(ref TStateMachine stateMachine)
            where TStateMachine : IAsyncStateMachine =>
            AsyncMethodBuilderCore.Start(ref stateMachine);

        public void AwaitOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.OnCompleted(AsyncStateMachineBox.MoveNextAction(ref _box, ref stateMachine));
        }

        public void AwaitUnsafeOnCompleted<TAwaiter, TStateMachine>(
            ref TAwaiter awaiter,
            ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
            where TStateMachine : IAsyncStateMachine
        {
            awaiter.UnsafeOnCompleted(AsyncStateMachineBox.MoveNextAction(ref _box, ref stateMachine));
        }

        public void Complete() => _box?.TrySetResult();
    }

    public readonly struct ConfiguredTaskAwaitable
    {
        private readonly global::System.Runtime.CompilerServices.TaskAwaiter _awaiter;
        private readonly global::System.Threading.Tasks.ConfigureAwaitOptions _options;

        internal ConfiguredTaskAwaitable(
            global::System.Runtime.CompilerServices.TaskAwaiter awaiter,
            bool continueOnCapturedContext)
        {
            _awaiter = awaiter;
            _options = continueOnCapturedContext
                ? global::System.Threading.Tasks.ConfigureAwaitOptions.ContinueOnCapturedContext
                : global::System.Threading.Tasks.ConfigureAwaitOptions.None;
        }

        internal ConfiguredTaskAwaitable(
            global::System.Runtime.CompilerServices.TaskAwaiter awaiter,
            global::System.Threading.Tasks.ConfigureAwaitOptions options)
        {
            _awaiter = awaiter;
            _options = options;
        }

        public ConfiguredTaskAwaiter GetAwaiter() =>
            new(_awaiter, _options);

        public readonly struct ConfiguredTaskAwaiter : ICriticalNotifyCompletion, INotifyCompletion
        {
            private readonly global::System.Runtime.CompilerServices.TaskAwaiter _awaiter;
            private readonly global::System.Threading.Tasks.ConfigureAwaitOptions _options;

            internal ConfiguredTaskAwaiter(
                global::System.Runtime.CompilerServices.TaskAwaiter awaiter,
                global::System.Threading.Tasks.ConfigureAwaitOptions options)
            {
                _awaiter = awaiter;
                _options = options;
            }

            public bool IsCompleted =>
                (_options & global::System.Threading.Tasks.ConfigureAwaitOptions.ForceYielding) == 0 &&
                _awaiter.IsCompleted;
            public void OnCompleted(Action continuation) =>
                _awaiter.OnCompleted(
                    continuation,
                    ContinueOnCapturedContext);
            public void UnsafeOnCompleted(Action continuation) =>
                _awaiter.UnsafeOnCompleted(
                    continuation,
                    ContinueOnCapturedContext);
            public void GetResult() => _awaiter.GetResult(
                suppressThrowing:
                    (_options & global::System.Threading.Tasks.ConfigureAwaitOptions.SuppressThrowing) != 0);

            private bool ContinueOnCapturedContext =>
                (_options & global::System.Threading.Tasks.ConfigureAwaitOptions.ContinueOnCapturedContext) != 0;
        }
    }

    public readonly struct ConfiguredTaskAwaitable<T>
    {
        private readonly global::System.Runtime.CompilerServices.TaskAwaiter<T> _awaiter;
        private readonly global::System.Threading.Tasks.ConfigureAwaitOptions _options;

        internal ConfiguredTaskAwaitable(
            global::System.Runtime.CompilerServices.TaskAwaiter<T> awaiter,
            bool continueOnCapturedContext)
        {
            _awaiter = awaiter;
            _options = continueOnCapturedContext
                ? global::System.Threading.Tasks.ConfigureAwaitOptions.ContinueOnCapturedContext
                : global::System.Threading.Tasks.ConfigureAwaitOptions.None;
        }

        internal ConfiguredTaskAwaitable(
            global::System.Runtime.CompilerServices.TaskAwaiter<T> awaiter,
            global::System.Threading.Tasks.ConfigureAwaitOptions options)
        {
            _awaiter = awaiter;
            _options = options;
        }

        public ConfiguredTaskAwaiter GetAwaiter() =>
            new(_awaiter, _options);

        public readonly struct ConfiguredTaskAwaiter : ICriticalNotifyCompletion, INotifyCompletion
        {
            private readonly global::System.Runtime.CompilerServices.TaskAwaiter<T> _awaiter;
            private readonly global::System.Threading.Tasks.ConfigureAwaitOptions _options;

            internal ConfiguredTaskAwaiter(
                global::System.Runtime.CompilerServices.TaskAwaiter<T> awaiter,
                global::System.Threading.Tasks.ConfigureAwaitOptions options)
            {
                _awaiter = awaiter;
                _options = options;
            }

            public bool IsCompleted =>
                (_options & global::System.Threading.Tasks.ConfigureAwaitOptions.ForceYielding) == 0 &&
                _awaiter.IsCompleted;
            public void OnCompleted(Action continuation) =>
                _awaiter.OnCompleted(
                    continuation,
                    ContinueOnCapturedContext);
            public void UnsafeOnCompleted(Action continuation) =>
                _awaiter.UnsafeOnCompleted(
                    continuation,
                    ContinueOnCapturedContext);
            public T GetResult() => _awaiter.GetResult();

            private bool ContinueOnCapturedContext =>
                (_options & global::System.Threading.Tasks.ConfigureAwaitOptions.ContinueOnCapturedContext) != 0;
        }
    }

    public readonly struct TaskAwaiter : ICriticalNotifyCompletion, INotifyCompletion
    {
        private readonly global::System.Threading.Tasks.Task _task;

        // As upstream: only the task's own GetAwaiter and ConfigureAwait make one, for a task that is never null, so the
        // constructor checks nothing and inlines into them.
        internal TaskAwaiter(global::System.Threading.Tasks.Task task) => _task = task;

        public bool IsCompleted => _task.IsCompleted;
        public void OnCompleted(Action continuation) =>
            _task.OnCompleted(continuation, flowExecutionContext: true);
        public void UnsafeOnCompleted(Action continuation) =>
            _task.OnCompleted(continuation, flowExecutionContext: false);
        internal void OnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _task.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: true);
        internal void UnsafeOnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _task.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: false);
        public void GetResult() => _task.GetVoidResult();
        internal void GetResult(bool suppressThrowing) =>
            _task.GetVoidResult(suppressThrowing);
    }

    public readonly struct TaskAwaiter<T> : ICriticalNotifyCompletion, INotifyCompletion
    {
        private readonly global::System.Threading.Tasks.Task<T> _task;

        // As TaskAwaiter's: made only for the task itself, never null.
        internal TaskAwaiter(global::System.Threading.Tasks.Task<T> task) => _task = task;

        public bool IsCompleted => _task.IsCompleted;
        public void OnCompleted(Action continuation) =>
            _task.OnCompleted(continuation, flowExecutionContext: true);
        public void UnsafeOnCompleted(Action continuation) =>
            _task.OnCompleted(continuation, flowExecutionContext: false);
        internal void OnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _task.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: true);
        internal void UnsafeOnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _task.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: false);
        public T GetResult() => _task.GetResult();
    }

    public readonly struct ValueTaskAwaiter : ICriticalNotifyCompletion, INotifyCompletion
    {
        private readonly global::System.Threading.Tasks.ValueTask _value;

        internal ValueTaskAwaiter(global::System.Threading.Tasks.ValueTask value) =>
            _value = value;

        public bool IsCompleted
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _value.IsCompleted;
        }
        public void OnCompleted(Action continuation) =>
            _value.OnCompleted(continuation, flowExecutionContext: true);
        public void UnsafeOnCompleted(Action continuation) =>
            _value.OnCompleted(continuation, flowExecutionContext: false);
        internal void OnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _value.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: true);
        internal void UnsafeOnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _value.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: false);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GetResult() => _value.GetResult();
    }

    public readonly struct ValueTaskAwaiter<T> : ICriticalNotifyCompletion, INotifyCompletion
    {
        private readonly global::System.Threading.Tasks.ValueTask<T> _value;

        internal ValueTaskAwaiter(global::System.Threading.Tasks.ValueTask<T> value) =>
            _value = value;

        public bool IsCompleted
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _value.IsCompleted;
        }
        public void OnCompleted(Action continuation) =>
            _value.OnCompleted(continuation, flowExecutionContext: true);
        public void UnsafeOnCompleted(Action continuation) =>
            _value.OnCompleted(continuation, flowExecutionContext: false);
        internal void OnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _value.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: true);
        internal void UnsafeOnCompleted(Action continuation, bool continueOnCapturedContext) =>
            _value.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext: false);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T GetResult() => _value.GetResult();
    }

}

namespace System.Threading.Tasks
{
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using System.Threading.Tasks.Sources;

    public enum TaskStatus
    {
        Created,
        WaitingForActivation,
        WaitingToRun,
        Running,
        WaitingForChildrenToComplete,
        RanToCompletion,
        Canceled,
        Faulted,
    }

    [Flags]
    public enum TaskCreationOptions
    {
        None = 0,
        PreferFairness = 1,
        LongRunning = 2,
        AttachedToParent = 4,
        DenyChildAttach = 8,
        HideScheduler = 16,
        RunContinuationsAsynchronously = 64,
    }

    [Flags]
    public enum TaskContinuationOptions
    {
        None = 0,
        PreferFairness = 1,
        LongRunning = 2,
        AttachedToParent = 4,
        DenyChildAttach = 8,
        HideScheduler = 16,
        LazyCancellation = 32,
        RunContinuationsAsynchronously = 64,
        NotOnRanToCompletion = 65_536,
        NotOnFaulted = 131_072,
        NotOnCanceled = 262_144,
        OnlyOnRanToCompletion = 393_216,
        OnlyOnFaulted = 327_680,
        OnlyOnCanceled = 196_608,
        ExecuteSynchronously = 524_288,
    }

    internal static class TaskCache
    {
        internal const int InclusiveInt32Min = -1;
        internal const int ExclusiveInt32Max = 9;

        // As upstream's cacheable tasks: shared, so Dispose leaves them alone.
        internal static Task<TResult> CreateCacheableTask<TResult>(TResult result) =>
            new Task<TResult>(result) { _doNotDispose = true };

        internal static class Boolean
        {
            internal static readonly Task<bool> TrueTask = CreateCacheableTask(true);
            internal static readonly Task<bool> FalseTask = CreateCacheableTask(false);
        }

        internal static class Int32
        {
            internal static readonly Task<int>[] Tasks = CreateTasks();

            private static Task<int>[] CreateTasks()
            {
                var tasks = new Task<int>[
                    ExclusiveInt32Max - InclusiveInt32Min];
                for (var index = 0; index < tasks.Length; index++)
                {
                    tasks[index] = CreateCacheableTask(
                        index + InclusiveInt32Min);
                }

                return tasks;
            }
        }
    }

    public partial class Task : IAsyncResult, IDisposable
    {
        public static TaskFactory Factory { get; } = new TaskFactory();
        // As upstream: one event per task, set when the task completes. It lives beside the task rather than in it, so a
        // task that never hands out its wait handle carries nothing for it.
        Threading.WaitHandle IAsyncResult.AsyncWaitHandle
        {
            get
            {
                // Pay for use: Dispose reaches the table only through this hook, set by the first wait handle.
                s_releaseCompletionEvent ??= static task =>
                {
                    if (CompletionEvents.Table.TryGetValue(task, out var completion))
                    {
                        completion.Event?.Dispose();
                        completion.Event = null;
                    }
                };
                ObjectDisposedException.ThrowIf(_disposed, this);
                var completion = CompletionEvents.Table.GetOrCreateValue(this);
                if (completion.Event is null)
                {
                    completion.Event = new Threading.ManualResetEvent(IsCompleted);
                    if (!IsCompleted)
                    {
                        RegisterContinuation(completion, runInlineIfCompleted: true);
                    }
                }
                return completion.Event;
            }
        }

        private static Action<Task>? s_releaseCompletionEvent;

        private static class CompletionEvents
        {
            internal static readonly Runtime.CompilerServices.ConditionalWeakTable<Task, CompletionEvent> Table = new();
        }

        private sealed class CompletionEvent : TaskContinuation
        {
            internal Threading.ManualResetEvent? Event;

            internal override void Run(Task antecedent, bool allowInline) => Event?.Set();
        }

        private static int s_nextId;
        private static readonly Task s_completedTask = CreateCompletedTask();
        private static Task? s_currentTask;

        // As upstream's Task.InternalCurrent: the task whose delegate is running on this thread.
        internal static Task? InternalCurrent => s_currentTask;

        private int _status;
        private int _id;
        private readonly object? _asyncState;
        private readonly TaskCreationOptions _creationOptions;
        private Threading.CancellationToken _cancellationToken;
        protected readonly Delegate? _action;
        protected bool _started;
        private bool _enteredExecution;
        private bool _isContinuation;
        private ContinueWithRegistration? _continuationActivation;
        private TaskScheduler? _scheduler;
        private Threading.ExecutionContext? _capturedContext;
        private CancellationTokenRegistration _cancellationRegistration;
        internal Exception? _exception;
        private bool _exceptionIsAggregateContainer;
        private List<TaskContinuation>? _continuations;
        private TaskExceptionTracker? _exceptionTracker;
        private Task? _parent;
        private Task? _nextFaultedSibling;
        // As upstream: a cached task ignores Dispose, and any other task remembers it was disposed.
        internal bool _doNotDispose;
        private bool _disposed;
        private bool _exceptionObservedByParent;
        private AttachedChildren? _attachedChildren;

        // Upstream's attached-child accounting: the parent completes once its delegate and every attached child have,
        // and the faults of children it did not observe join its own. Allocated only when a child attaches.
        private sealed class AttachedChildren
        {
            internal int Pending;
            // Faulted children, newest first, chained through _nextFaultedSibling (no list to instantiate).
            internal Task? FaultedChildren;
            internal bool WaitingForChildren;
            internal int OwnOutcome;
            internal Exception? OwnException;
            internal bool OwnExceptionIsAggregateContainer;
        }

        // The delegate has finished but attached children are still running: hold the delegate's outcome until the last
        // child completes. False when there is nothing to wait for or merge.
        private bool DeferForAttachedChildren(int outcome, Exception? exception, bool aggregateContainer)
        {
            var children = _attachedChildren;
            if (children is null || children.WaitingForChildren || (children.Pending == 0 && children.FaultedChildren is null))
            {
                return false;
            }

            children.OwnOutcome = outcome;
            children.OwnException = exception;
            children.OwnExceptionIsAggregateContainer = aggregateContainer;
            children.WaitingForChildren = true;
            if (children.Pending == 0)
            {
                FinishWithAttachedChildren(children);
            }

            return true;
        }

        private void ProcessChildCompletion(Task child)
        {
            var children = _attachedChildren!;
            if (child._status == 2)
            {
                child._nextFaultedSibling = children.FaultedChildren;
                children.FaultedChildren = child;
            }

            if (--children.Pending == 0 && children.WaitingForChildren)
            {
                FinishWithAttachedChildren(children);
            }
        }

        private void FinishWithAttachedChildren(AttachedChildren children)
        {
            _attachedChildren = null;
            // As upstream: a child's fault counts unless the parent observed it (through Wait or Result) by now. Upstream
            // adds them in completion order; the chain is newest first, so it is filled from the end.
            int childFaults = 0;
            for (var child = children.FaultedChildren; child is not null; child = child._nextFaultedSibling)
            {
                if (!child._exceptionObservedByParent)
                {
                    childFaults++;
                }
            }

            if (children.OwnOutcome == 2 || childFaults != 0)
            {
                var own = children.OwnOutcome != 2 ? null
                    : children.OwnExceptionIsAggregateContainer ? ((AggregateException)children.OwnException!).InnerExceptions
                    : null;
                int ownCount = children.OwnOutcome != 2 ? 0 : own?.Count ?? 1;
                var exceptions = new Exception[ownCount + childFaults];
                for (int index = 0; index < ownCount; index++)
                {
                    exceptions[index] = own is null ? children.OwnException! : own[index];
                }

                int next = exceptions.Length;
                for (var child = children.FaultedChildren; child is not null; child = child._nextFaultedSibling)
                {
                    if (!child._exceptionObservedByParent)
                    {
                        exceptions[--next] = child.Exception!;
                    }
                }

                TrySetException(new AggregateException(exceptions), aggregateContainer: true);
            }
            else if (children.OwnOutcome == 3)
            {
                TrySetCanceled(children.OwnException!);
            }
            else
            {
                TrySetResult();
            }
        }

        // As upstream's FinishStageThree: an attached child tells its parent before its own continuations run.
        private void NotifyParentOfCompletion()
        {
            if (_parent is { } parent)
            {
                _parent = null;
                parent.ProcessChildCompletion(this);
            }
        }

        // A promise: TaskCreationOptions.None has nothing to validate or attach, so every field keeps its default.
        internal Task()
        {
        }

        // As upstream's Task(bool canceled, ...) for a result: a task created already run to completion, so it skips
        // the completion path (it cannot have a delegate, registration, parent or continuation yet).
        private protected Task(bool ranToCompletion) => _status = ranToCompletion ? 1 : 0;

        internal Task(object? state, TaskCreationOptions creationOptions)
        {
            const TaskCreationOptions validOptions =
                TaskCreationOptions.PreferFairness |
                TaskCreationOptions.LongRunning |
                TaskCreationOptions.AttachedToParent |
                TaskCreationOptions.DenyChildAttach |
                TaskCreationOptions.HideScheduler |
                TaskCreationOptions.RunContinuationsAsynchronously;
            if ((creationOptions & ~validOptions) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(creationOptions));
            }
            // As upstream: a task created with AttachedToParent while another task's delegate runs attaches to that
            // task, unless the parent denies children.
            if ((creationOptions & TaskCreationOptions.AttachedToParent) != 0 && s_currentTask is { } parent &&
                (parent._creationOptions & TaskCreationOptions.DenyChildAttach) == 0)
            {
                _parent = parent;
                (parent._attachedChildren ??= new AttachedChildren()).Pending++;
            }

            _asyncState = state;
            _creationOptions = creationOptions;
            _cancellationToken = default;
            _action = null;
        }

        public Task(Action action)
            : this(action, null, default, TaskCreationOptions.None)
        {
        }

        public Task(Action action, Threading.CancellationToken cancellationToken)
            : this(action, null, cancellationToken, TaskCreationOptions.None)
        {
        }

        public Task(
            Action action,
            Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions)
            : this(action, null, cancellationToken, creationOptions)
        {
        }

        public Task(Action action, TaskCreationOptions creationOptions)
            : this(action, null, default, creationOptions)
        {
        }

        public Task(Action<object?> action, object? state)
            : this(action, state, default, TaskCreationOptions.None)
        {
        }

        public Task(
            Action<object?> action,
            object? state,
            Threading.CancellationToken cancellationToken)
            : this(action, state, cancellationToken, TaskCreationOptions.None)
        {
        }

        public Task(
            Action<object?> action,
            object? state,
            TaskCreationOptions creationOptions)
            : this(action, state, default, creationOptions)
        {
        }

        public Task(
            Action<object?> action,
            object? state,
            Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions)
            : this((Delegate)action, state, cancellationToken, creationOptions)
        {
        }

        protected Task(
            Delegate? action,
            object? state,
            Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions)
            : this(action, state, cancellationToken, creationOptions, false)
        {
        }

        internal Task(Delegate? action, object? state, Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions, bool queuedByRuntime)
            : this(state, creationOptions)
        {
            _action = action ?? throw new ArgumentNullException(nameof(action));
            _capturedContext = Threading.ExecutionContext.Capture();
            _cancellationToken = cancellationToken;
            // Factory tasks are queued even when precanceled. ExecuteEntry checks
            // cancellation at dispatch, matching upstream QueuedByRuntime behavior.
            if (queuedByRuntime) return;
            if (cancellationToken.IsCancellationRequested)
            {
                SetCanceled(new TaskCanceledException(
                    message: null,
                    innerException: null,
                    cancellationToken));
            }
            else if (cancellationToken.CanBeCanceled)
            {
                _cancellationRegistration = cancellationToken.UnsafeRegister(
                    static state => ((Task)state!).CancelFromToken(),
                    this);
            }
        }

        // _status is 0 until the task completes, then 1, 2 or 3; one comparison keeps the getter inlinable.
        public bool IsCompleted => _status != 0;
        public bool IsCompletedSuccessfully => _status == 1;
        [global::System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(Exception))]
        public bool IsFaulted => _status == 2;
        public bool IsCanceled => _status == 3;
        public TaskStatus Status => _status switch
        {
            1 => TaskStatus.RanToCompletion,
            2 => TaskStatus.Faulted,
            3 => TaskStatus.Canceled,
            _ => _attachedChildren is { WaitingForChildren: true } ? TaskStatus.WaitingForChildrenToComplete
                : _action is not null || _isContinuation
                ? (_enteredExecution ? TaskStatus.Running : _started ? TaskStatus.WaitingToRun
                    : _isContinuation ? TaskStatus.WaitingForActivation : TaskStatus.Created)
                : TaskStatus.WaitingForActivation,
        };
        public TaskCreationOptions CreationOptions => _creationOptions;
        public object? AsyncState => _asyncState;
        // As upstream: a task's ID is assigned the first time it is read, and 0 is skipped when the counter wraps.
        public int Id
        {
            get
            {
                if (_id == 0)
                {
                    int newId;
                    do
                    {
                        newId = ++s_nextId;
                    }
                    while (newId == 0);

                    _id = newId;
                }

                return _id;
            }
        }

        public static int? CurrentId => s_currentTask?.Id;
        internal static TaskScheduler? InternalCurrentScheduler =>
            s_currentTask is { } task && (task._creationOptions & TaskCreationOptions.HideScheduler) == 0
                ? task._scheduler
                : null;
        internal TaskScheduler? ExecutingTaskScheduler => _scheduler;
        internal bool HasEnteredExecution => _enteredExecution;
        public AggregateException? Exception => IsFaulted && _exception is not null
            ? ObserveException(_exception, _exceptionIsAggregateContainer)
            : null;
        public bool CompletedSynchronously => false;
        internal Threading.CancellationToken CancellationToken => _cancellationToken;
        internal bool ExceptionIsAggregateContainer => _exceptionIsAggregateContainer;

        // As upstream's s_cachedCompleted: created already run to completion, so reading CompletedTask (a writer's idle
        // async-write task, for example) does not reach the completion path.
        private static Task CreateCompletedTask()
        {
            var task = new Task(ranToCompletion: true);
            task._doNotDispose = true;
            return task;
        }

        public static Task CompletedTask
        {
            [Intrinsic]
            get => s_completedTask;
        }

        public global::System.Runtime.CompilerServices.TaskAwaiter GetAwaiter() => new(this);

        [Intrinsic]
        public ConfiguredTaskAwaitable ConfigureAwait(bool continueOnCapturedContext) =>
            new(new global::System.Runtime.CompilerServices.TaskAwaiter(this), continueOnCapturedContext);

        [Intrinsic]
        public ConfiguredTaskAwaitable ConfigureAwait(ConfigureAwaitOptions options)
        {
            const ConfigureAwaitOptions validOptions =
                ConfigureAwaitOptions.ContinueOnCapturedContext |
                ConfigureAwaitOptions.SuppressThrowing |
                ConfigureAwaitOptions.ForceYielding;
            if ((options & ~validOptions) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options));
            }

            return new ConfiguredTaskAwaitable(
                new global::System.Runtime.CompilerServices.TaskAwaiter(this),
                options);
        }

        public static Task Delay(int millisecondsDelay)
            => Delay(millisecondsDelay, default);

        public static Task Delay(
            int millisecondsDelay,
            Threading.CancellationToken cancellationToken)
        {
            if (millisecondsDelay < -1)
            {
                throw new ArgumentOutOfRangeException();
            }
            return DelayCore(millisecondsDelay, cancellationToken);
        }

        private static Task DelayCore(
            long millisecondsDelay,
            Threading.CancellationToken cancellationToken)
        {
            var task = new Task();
            if (cancellationToken.IsCancellationRequested)
            {
                task.SetCanceled(new TaskCanceledException(
                    message: null,
                    innerException: null,
                    cancellationToken));
                return task;
            }
            if (millisecondsDelay == 0)
            {
                return CompletedTask;
            }
            var scheduled = default(IPlatformSchedule?);
            var registration = default(Threading.CancellationTokenRegistration);
            registration = cancellationToken.UnsafeRegister(_ =>
            {
                scheduled?.Cancel();
                scheduled = null;
                task.TrySetCanceled(
                    new TaskCanceledException(
                        message: null,
                        innerException: null,
                        cancellationToken),
                    forceAsyncContinuations: true);
            }, null);
            if (!task.IsCompleted && millisecondsDelay >= 0)
            {
                scheduled = PlatformServices.Scheduler.Schedule(
                    () =>
                    {
                        scheduled?.Cancel();
                        scheduled = null;
                        registration.Dispose();
                        task.TrySetResult();
                    },
                    checked((ulong)millisecondsDelay * 1_000_000));
            }
            return task;
        }

        public static Task Delay(TimeSpan delay) =>
            Delay(delay, default(Threading.CancellationToken));

        public static Task Delay(TimeSpan delay, TimeProvider timeProvider) =>
            Delay(delay, timeProvider, default);

        public static Task Delay(
            TimeSpan delay,
            TimeProvider timeProvider,
            Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);
            var milliseconds = DelayMilliseconds(delay);
            if (ReferenceEquals(timeProvider, TimeProvider.System))
            {
                return DelayCore(milliseconds, cancellationToken);
            }

            var task = new Task();
            if (cancellationToken.IsCancellationRequested)
            {
                task.SetCanceled(new TaskCanceledException(
                    message: null,
                    innerException: null,
                    cancellationToken));
                return task;
            }
            if (milliseconds == 0)
            {
                return CompletedTask;
            }

            Threading.ITimer? timer = null;
            var registration = default(Threading.CancellationTokenRegistration);
            registration = cancellationToken.UnsafeRegister(_ =>
            {
                timer?.Dispose();
                timer = null;
                task.TrySetCanceled(
                    new TaskCanceledException(
                        message: null,
                        innerException: null,
                        cancellationToken),
                    forceAsyncContinuations: true);
            }, null);
            if (milliseconds >= 0 && !task.IsCompleted)
            {
                using (Threading.ExecutionContext.SuppressFlowWhileCreatingTimer())
                {
                    timer = timeProvider.CreateTimer(
                        _ =>
                        {
                            timer?.Dispose();
                            timer = null;
                            registration.Dispose();
                            task.TrySetResult();
                        },
                        null,
                        TimeSpan.FromMilliseconds(milliseconds),
                        Timeout.InfiniteTimeSpan);
                }
            }
            return task;
        }

        public static Task Delay(TimeSpan delay, Threading.CancellationToken cancellationToken)
        {
            var milliseconds = DelayMilliseconds(delay);
            return DelayCore(milliseconds, cancellationToken);
        }

        internal static long DelayMilliseconds(TimeSpan delay)
        {
            if (delay.Ticks < -TimeSpan.TicksPerMillisecond)
            {
                throw new ArgumentOutOfRangeException(nameof(delay));
            }
            if (delay.Ticks == -TimeSpan.TicksPerMillisecond)
            {
                return -1;
            }
            var milliseconds = delay.Ticks / TimeSpan.TicksPerMillisecond;
            return milliseconds > uint.MaxValue - 1L
                ? throw new ArgumentOutOfRangeException(nameof(delay))
                : milliseconds;
        }

        public static Task FromException(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }
            var task = new Task();
            task.SetException(exception);
            return task;
        }

        [Intrinsic]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Task<TResult> FromResult<TResult>(TResult result)
        {
            if (result is null)
            {
                return TaskResultCache<TResult>.DefaultTask;
            }

            if (typeof(TResult) == typeof(bool))
            {
                var value = Unsafe.As<TResult, bool>(ref result);
                var task = value
                    ? TaskCache.Boolean.TrueTask
                    : TaskCache.Boolean.FalseTask;
                return Unsafe.As<Task<bool>, Task<TResult>>(ref task);
            }

            if (typeof(TResult) == typeof(int))
            {
                var value = Unsafe.As<TResult, int>(ref result);
                if ((uint)(value - TaskCache.InclusiveInt32Min) <
                    TaskCache.ExclusiveInt32Max - TaskCache.InclusiveInt32Min)
                {
                    var task = TaskCache.Int32.Tasks[
                        value - TaskCache.InclusiveInt32Min];
                    return Unsafe.As<Task<int>, Task<TResult>>(ref task);
                }
            }
            else if (!RuntimeHelpers.IsReferenceOrContainsReferences<TResult>() &&
                IsDefaultResult(result))
            {
                return TaskResultCache<TResult>.DefaultTask;
            }

            return new Task<TResult>(result);
        }

        private static bool IsDefaultResult<TResult>(TResult result)
        {
            ref var data = ref Unsafe.As<TResult, byte>(ref result);
            return Unsafe.SizeOf<TResult>() switch
            {
                1 => data == 0,
                2 => Unsafe.ReadUnaligned<ushort>(ref data) == 0,
                4 => Unsafe.ReadUnaligned<uint>(ref data) == 0,
                8 => Unsafe.ReadUnaligned<ulong>(ref data) == 0,
                16 => Unsafe.ReadUnaligned<ulong>(ref data) == 0 &&
                    Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(
                        ref data,
                        8)) == 0,
                _ => false,
            };
        }

        private static class TaskResultCache<TResult>
        {
            internal static readonly Task<TResult> DefaultTask =
                TaskCache.CreateCacheableTask(default(TResult)!);
        }

        public static Task<TResult> FromException<TResult>(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }
            var task = new Task<TResult>();
            task.SetException(exception);
            return task;
        }

        public static Task<TResult> FromCanceled<TResult>(Threading.CancellationToken cancellationToken)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new ArgumentOutOfRangeException();
            }
            var task = new Task<TResult>();
            task.SetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
            return task;
        }

        public static Task FromCanceled(Threading.CancellationToken cancellationToken)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new ArgumentOutOfRangeException();
            }
            var task = new Task();
            task.SetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
            return task;
        }

        public static Task WhenAll(IEnumerable<Task> tasks) =>
            WhenAll(MaterializeTasks(tasks));

        public static Task WhenAll(params Task[] tasks)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            if (tasks.Length == 0)
            {
                return CompletedTask;
            }
            for (var index = 0; index < tasks.Length; index++)
            {
                if (tasks[index] is null)
                {
                    throw new ArgumentException(System.SR.Task_MultiTaskContinuation_NullTask, nameof(tasks));
                }
            }
            if (tasks.Length == 1)
            {
                return tasks[0];
            }
            var completion = new TaskCompletionSource();
            var remaining = tasks.Length;
            var errors = new List<Exception>();
            var canceled = false;
            var canceledToken = default(Threading.CancellationToken);
            void Observe(Task task)
            {
                if (task.IsFaulted)
                {
                    // WhenAll consumes each child fault; its own task retains
                    // responsibility for reporting an ignored aggregate.
                    task.GetVoidResult(suppressThrowing: true);
                    // A task faulted with several exceptions holds them in its own aggregate; one
                    // faulted with an AggregateException holds that exception, unflattened.
                    if (task._exceptionIsAggregateContainer && task._exception is AggregateException aggregate)
                    {
                        foreach (var exception in aggregate.InnerExceptions)
                        {
                            errors.Add(exception);
                        }
                    }
                    else if (task._exception is not null)
                    {
                        errors.Add(task._exception);
                    }
                }
                else if (task.IsCanceled)
                {
                    if (!canceled)
                    {
                        canceledToken = task.CancellationToken;
                    }
                    canceled = true;
                }
                if (--remaining != 0)
                {
                    return;
                }
                if (errors.Count != 0)
                {
                    completion.TrySetException(errors);
                }
                else if (canceled)
                {
                    completion.TrySetCanceled(canceledToken);
                }
                else
                {
                    completion.TrySetResult();
                }
            }
            foreach (var task in tasks)
            {
                task.RegisterContinuation(
                    () => Observe(task),
                    continueOnCapturedContext: false,
                    flowExecutionContext: false,
                    runAsynchronously: false,
                    runInlineIfCompleted: true);
            }
            return completion.Task;
        }

        public static Task WhenAll(params ReadOnlySpan<Task> tasks)
        {
            var materialized = new Task[tasks.Length];
            for (var index = 0; index < tasks.Length; index++)
            {
                materialized[index] = tasks[index];
            }
            return WhenAll(materialized);
        }

        public static Task<TResult[]> WhenAll<TResult>(IEnumerable<Task<TResult>> tasks) =>
            WhenAll(MaterializeTasks(tasks));

        public static Task<TResult[]> WhenAll<TResult>(params Task<TResult>[] tasks)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            if (tasks.Length == 0)
            {
                return FromResult(new TResult[0]);
            }
            for (var index = 0; index < tasks.Length; index++)
            {
                if (tasks[index] is null)
                {
                    throw new ArgumentException(System.SR.Task_MultiTaskContinuation_NullTask, nameof(tasks));
                }
            }
            var completion = new TaskCompletionSource<TResult[]>();
            var results = new TResult[tasks.Length];
            var remaining = tasks.Length;
            var errors = new List<Exception>();
            var canceled = false;
            var canceledToken = default(Threading.CancellationToken);
            void Observe(Task<TResult> task, int index)
            {
                if (task.IsFaulted)
                {
                    // WhenAll consumes each child fault; its own task retains
                    // responsibility for reporting an ignored aggregate.
                    task.GetVoidResult(suppressThrowing: true);
                    // A task faulted with several exceptions holds them in its own aggregate; one
                    // faulted with an AggregateException holds that exception, unflattened.
                    if (task._exceptionIsAggregateContainer && task._exception is AggregateException aggregate)
                    {
                        foreach (var exception in aggregate.InnerExceptions)
                        {
                            errors.Add(exception);
                        }
                    }
                    else if (task._exception is not null)
                    {
                        errors.Add(task._exception);
                    }
                }
                else if (task.IsCanceled)
                {
                    if (!canceled)
                    {
                        canceledToken = task.CancellationToken;
                    }
                    canceled = true;
                }
                else
                {
                    results[index] = task._result;
                }
                if (--remaining != 0)
                {
                    return;
                }
                if (errors.Count != 0)
                {
                    completion.TrySetException(errors);
                }
                else if (canceled)
                {
                    completion.TrySetCanceled(canceledToken);
                }
                else
                {
                    completion.TrySetResult(results);
                }
            }
            for (var index = 0; index < tasks.Length; index++)
            {
                var task = tasks[index];
                var capturedIndex = index;
                task.RegisterContinuation(
                    () => Observe(task, capturedIndex),
                    continueOnCapturedContext: false,
                    flowExecutionContext: false,
                    runAsynchronously: false,
                    runInlineIfCompleted: true);
            }
            return completion.Task;
        }

        public static Task<TResult[]> WhenAll<TResult>(params ReadOnlySpan<Task<TResult>> tasks)
        {
            var materialized = new Task<TResult>[tasks.Length];
            for (var index = 0; index < tasks.Length; index++)
            {
                materialized[index] = tasks[index];
            }
            return WhenAll(materialized);
        }

        public static Task<Task> WhenAny(IEnumerable<Task> tasks) =>
            WhenAny(MaterializeTasks(tasks));

        public static Task<Task> WhenAny(Task task1, Task task2) =>
            WhenAny(new[] { task1, task2 });

        public static Task<Task> WhenAny(params Task[] tasks)
            => WhenAnyCore(tasks);

        public static Task<Task> WhenAny(params ReadOnlySpan<Task> tasks)
        {
            var materialized = new Task[tasks.Length];
            for (var index = 0; index < tasks.Length; index++)
            {
                materialized[index] = tasks[index];
            }
            return WhenAny(materialized);
        }

        public static Task<Task<TResult>> WhenAny<TResult>(IEnumerable<Task<TResult>> tasks) =>
            WhenAny(MaterializeTasks(tasks));

        public static Task<Task<TResult>> WhenAny<TResult>(Task<TResult> task1, Task<TResult> task2) =>
            WhenAny(new[] { task1, task2 });

        public static Task<Task<TResult>> WhenAny<TResult>(params Task<TResult>[] tasks)
            => WhenAnyCore(tasks);

        public static Task<Task<TResult>> WhenAny<TResult>(params ReadOnlySpan<Task<TResult>> tasks)
        {
            var materialized = new Task<TResult>[tasks.Length];
            for (var index = 0; index < tasks.Length; index++)
            {
                materialized[index] = tasks[index];
            }
            return WhenAny(materialized);
        }

        private static Task<TTask> WhenAnyCore<TTask>(TTask[] tasks)
            where TTask : Task
        {
            ArgumentNullException.ThrowIfNull(tasks);
            if (tasks.Length == 0)
            {
                throw new ArgumentException(System.SR.Task_MultiTaskContinuation_EmptyTaskList, nameof(tasks));
            }

            var snapshot = new TTask[tasks.Length];
            for (var index = 0; index < tasks.Length; index++)
            {
                snapshot[index] = tasks[index] ??
                    throw new ArgumentException(System.SR.Task_MultiTaskContinuation_NullTask, nameof(tasks));
            }

            var completion = new TaskCompletionSource<TTask>();
            new WhenAnyContinuation<TTask>(snapshot, completion).Register();
            return completion.Task;
        }

        private sealed class WhenAnyContinuation<TTask> : TaskContinuation
            where TTask : Task
        {
            private TTask[]? _tasks;
            private TaskCompletionSource<TTask>? _completion;

            internal WhenAnyContinuation(
                TTask[] tasks,
                TaskCompletionSource<TTask> completion)
            {
                _tasks = tasks;
                _completion = completion;
            }

            internal void Register()
            {
                var tasks = _tasks!;
                for (var index = 0;
                    index < tasks.Length && _completion is not null;
                    index++)
                {
                    tasks[index].RegisterContinuation(
                        this,
                        runInlineIfCompleted: true);
                }
            }

            internal override void Run(Task antecedent, bool allowInline)
            {
                var completion = _completion;
                if (completion is null)
                {
                    return;
                }

                var tasks = _tasks!;
                _completion = null;
                _tasks = null;
                foreach (var task in tasks)
                {
                    task.RemoveContinuation(this);
                }

                completion.TrySetResult((TTask)antecedent);
            }
        }

        public Task WaitAsync(Threading.CancellationToken cancellationToken)
        {
            if (IsCompleted)
            {
                return this;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }
            var completion = new TaskCompletionSource();
            CancellationTokenRegistration registration = default;
            void CompleteFromSource()
            {
                if (completion.Task.IsCompleted)
                {
                    return;
                }
                if (IsFaulted)
                {
                    GetVoidResult(suppressThrowing: true);
                    completion.TrySetException(
                        _exception!,
                        ExceptionIsAggregateContainer);
                }
                else if (IsCanceled)
                {
                    completion.TrySetCanceled(CancellationToken);
                }
                else
                {
                    completion.TrySetResult();
                }
                registration.Dispose();
            }
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.UnsafeRegister(
                    static state =>
                    {
                        var cancellation =
                            ((TaskCompletionSource, Threading.CancellationToken))state!;
                        cancellation.Item1.TrySetCanceled(cancellation.Item2);
                    },
                    (completion, cancellationToken));
            }
            OnCompleted(CompleteFromSource, continueOnCapturedContext: false);
            return completion.Task;
        }

        public Task WaitAsync(TimeSpan timeout) =>
            WaitAsync(timeout, default(Threading.CancellationToken));

        public Task WaitAsync(TimeSpan timeout, TimeProvider timeProvider) =>
            WaitAsync(timeout, timeProvider, default);

        public Task WaitAsync(
            TimeSpan timeout,
            TimeProvider timeProvider,
            Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);
            if (ReferenceEquals(timeProvider, TimeProvider.System))
            {
                return WaitAsync(timeout, cancellationToken);
            }

            var milliseconds = DelayMilliseconds(timeout);
            if (IsCompleted)
            {
                return this;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }
            if (milliseconds == 0)
            {
                return FromException(new TimeoutException());
            }

            var completion = new TaskCompletionSource();
            Threading.ITimer? timer = null;
            CancellationTokenRegistration registration = default;
            void CompleteFromSource()
            {
                if (completion.Task.IsCompleted)
                {
                    return;
                }
                timer?.Dispose();
                timer = null;
                registration.Dispose();
                if (IsFaulted)
                {
                    GetVoidResult(suppressThrowing: true);
                    completion.TrySetException(
                        _exception!,
                        ExceptionIsAggregateContainer);
                }
                else if (IsCanceled)
                {
                    completion.TrySetCanceled(CancellationToken);
                }
                else
                {
                    completion.TrySetResult();
                }
            }
            void Cancel()
            {
                timer?.Dispose();
                timer = null;
                completion.TrySetCanceled(cancellationToken);
            }
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.UnsafeRegister(
                    _ => Cancel(),
                    null);
            }
            OnCompleted(CompleteFromSource, continueOnCapturedContext: false);
            if (milliseconds >= 0 && !completion.Task.IsCompleted)
            {
                using (Threading.ExecutionContext.SuppressFlowWhileCreatingTimer())
                {
                    timer = timeProvider.CreateTimer(
                        _ =>
                        {
                            timer = null;
                            registration.Dispose();
                            completion.TrySetException(new TimeoutException());
                        },
                        null,
                        TimeSpan.FromMilliseconds(milliseconds),
                        Timeout.InfiniteTimeSpan);
                }
            }
            return completion.Task;
        }

        public Task WaitAsync(TimeSpan timeout, Threading.CancellationToken cancellationToken)
        {
            var milliseconds = DelayMilliseconds(timeout);
            if (IsCompleted)
            {
                return this;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }
            if (milliseconds == 0)
            {
                return FromException(new TimeoutException());
            }
            var completion = new TaskCompletionSource();
            IPlatformSchedule? scheduled = null;
            CancellationTokenRegistration registration = default;
            void CompleteFromSource()
            {
                if (completion.Task.IsCompleted)
                {
                    return;
                }
                scheduled?.Cancel();
                scheduled = null;
                registration.Dispose();
                if (IsFaulted)
                {
                    GetVoidResult(suppressThrowing: true);
                    completion.TrySetException(
                        _exception!,
                        ExceptionIsAggregateContainer);
                }
                else if (IsCanceled)
                {
                    completion.TrySetCanceled(CancellationToken);
                }
                else
                {
                    completion.TrySetResult();
                }
            }
            void Cancel()
            {
                scheduled?.Cancel();
                scheduled = null;
                completion.TrySetCanceled(cancellationToken);
            }
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.UnsafeRegister(
                    _ => Cancel(),
                    null);
            }
            OnCompleted(CompleteFromSource, continueOnCapturedContext: false);
            if (milliseconds >= 0 && !completion.Task.IsCompleted)
            {
                scheduled = PlatformServices.Scheduler.Schedule(
                    () =>
                    {
                        scheduled = null;
                        registration.Dispose();
                        completion.TrySetException(new TimeoutException());
                    },
                    checked((ulong)milliseconds * 1_000_000));
            }
            return completion.Task;
        }

        private static Task[] MaterializeTasks(IEnumerable<Task> tasks)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            var materialized = new List<Task>();
            foreach (var task in tasks)
            {
                materialized.Add(task ?? throw new ArgumentException(System.SR.Task_MultiTaskContinuation_NullTask, nameof(tasks)));
            }
            return materialized.ToArray();
        }

        private static Task<TResult>[] MaterializeTasks<TResult>(IEnumerable<Task<TResult>> tasks)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            var materialized = new List<Task<TResult>>();
            foreach (var task in tasks)
            {
                materialized.Add(task ?? throw new ArgumentException(System.SR.Task_MultiTaskContinuation_NullTask, nameof(tasks)));
            }
            return materialized.ToArray();
        }

        // As upstream's Task.Run: the work is queued to the default scheduler, which runs it on the reactor's one thread
        // (as upstream's single-threaded WASI ThreadPool does), and attached children are denied.
        public static Task Run(Action action) => Run(action, Threading.CancellationToken.None);

        public static Task Run(Action action, Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(action);
            return Factory.StartNew(action, cancellationToken, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
        }

        public static Task<TResult> Run<TResult>(Func<TResult> function) => Run(function, Threading.CancellationToken.None);

        public static Task<TResult> Run<TResult>(Func<TResult> function, Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(function);
            return Task<TResult>.Factory.StartNew(function, cancellationToken, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
        }

        public static Task Run(Func<Task?> function) => Run(function, Threading.CancellationToken.None);

        public static Task Run(Func<Task?> function, Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(function);
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }

            var outer = Task<Task?>.Factory.StartNew(function, cancellationToken, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
            var proxy = new Task();
            outer.ContinueWith(static (completed, state) =>
            {
                var promise = (Task)state!;
                if (TryCompleteRunProxy(promise, completed, lookForCancellation: true))
                {
                    return;
                }

                var inner = ((Task<Task?>)completed)._result;
                if (inner is null)
                {
                    promise.TrySetCanceled(new TaskCanceledException(promise));
                    return;
                }

                inner.ContinueWith(static (done, state) =>
                {
                    var promise = (Task)state!;
                    if (!TryCompleteRunProxy(promise, done, lookForCancellation: false))
                    {
                        promise.TrySetResult();
                    }
                }, promise, Threading.CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }, proxy, Threading.CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return proxy;
        }

        public static Task<TResult> Run<TResult>(Func<Task<TResult>?> function) => Run(function, Threading.CancellationToken.None);

        public static Task<TResult> Run<TResult>(Func<Task<TResult>?> function, Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(function);
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled<TResult>(cancellationToken);
            }

            var outer = Task<Task<TResult>?>.Factory.StartNew(function, cancellationToken, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
            var proxy = new Task<TResult>();
            outer.ContinueWith(static (completed, state) =>
            {
                var promise = (Task<TResult>)state!;
                if (TryCompleteRunProxy(promise, completed, lookForCancellation: true))
                {
                    return;
                }

                var inner = ((Task<Task<TResult>?>)completed)._result;
                if (inner is null)
                {
                    promise.TrySetCanceled(new TaskCanceledException(promise));
                    return;
                }

                inner.ContinueWith(static (done, state) =>
                {
                    var promise = (Task<TResult>)state!;
                    if (!TryCompleteRunProxy(promise, done, lookForCancellation: false))
                    {
                        promise.TrySetResult(((Task<TResult>)done)._result);
                    }
                }, promise, Threading.CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }, proxy, Threading.CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return proxy;
        }

        // Upstream's UnwrapPromise: a canceled or faulted source completes the proxy the same way, keeping every
        // exception; for the outer task (lookForCancellation), an OperationCanceledException the function threw
        // cancels the proxy instead of faulting it. False when the source ran to completion.
        private static bool TryCompleteRunProxy(Task proxy, Task source, bool lookForCancellation)
        {
            switch (source._status)
            {
                case 2:
                    var first = source._exceptionIsAggregateContainer
                        ? ((AggregateException)source._exception!).InnerExceptions[0]
                        : source._exception!;
                    if (lookForCancellation && first is OperationCanceledException cancellation)
                    {
                        proxy.TrySetCanceled(cancellation);
                    }
                    else
                    {
                        proxy.TrySetException(source._exception!, source._exceptionIsAggregateContainer);
                    }

                    return true;
                case 3:
                    proxy.TrySetCanceled(source._exception!);
                    return true;
                default:
                    return false;
            }
        }

        public static global::System.Runtime.CompilerServices.YieldAwaitable Yield() => new();

        internal static void QueueYieldContinuation(
            Action continuation,
            bool flowExecutionContext)
        {
            ArgumentNullException.ThrowIfNull(continuation);
            CreateContinuationRegistration(
                continuation,
                continueOnCapturedContext: true,
                flowExecutionContext,
                runAsynchronously: true,
                clearCurrentTask: true,
                captureSchedulerExecutionContext: true).Schedule();
        }

        internal static void ScheduleAwaitContinuation(
            TaskScheduler scheduler,
            Action continuation)
        {
            ArgumentNullException.ThrowIfNull(scheduler);
            ArgumentNullException.ThrowIfNull(continuation);
            new AwaitContinuationTask(continuation).Schedule(scheduler);
        }

        internal void OnCompleted(
            Action continuation,
            bool continueOnCapturedContext = true,
            bool flowExecutionContext = false) =>
            RegisterContinuation(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext,
                runAsynchronously: false,
                runInlineIfCompleted: false,
                clearCurrentTask: true);

        internal void RegisterContinuation(
            Action continuation,
            bool continueOnCapturedContext,
            bool flowExecutionContext,
            bool runAsynchronously,
            bool runInlineIfCompleted,
            bool clearCurrentTask = false)
        {
            if (continuation == null)
            {
                throw new ArgumentNullException(nameof(continuation));
            }

            var registration = CreateContinuationRegistration(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext,
                runAsynchronously,
                clearCurrentTask);

            if (_status == 0)
            {
                (_continuations ??= new List<TaskContinuation>()).Add(registration);
                return;
            }

            registration.Run(this, runInlineIfCompleted);
        }

        private void RegisterContinuation(
            TaskContinuation continuation,
            bool runInlineIfCompleted)
        {
            if (_status == 0)
            {
                (_continuations ??= new List<TaskContinuation>()).Add(continuation);
                return;
            }

            continuation.Run(this, runInlineIfCompleted);
        }

        private void RemoveContinuation(TaskContinuation continuation) =>
            _continuations?.Remove(continuation);

        private static ContinuationRegistration CreateContinuationRegistration(
            Action continuation,
            bool continueOnCapturedContext,
            bool flowExecutionContext,
            bool runAsynchronously,
            bool clearCurrentTask,
            bool captureSchedulerExecutionContext = false) =>
            new ContinuationRegistration(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext,
                runAsynchronously,
                clearCurrentTask,
                captureSchedulerExecutionContext);

        public void Start() => Start(TaskScheduler.Current);

        public void Start(TaskScheduler scheduler)
        {
            ArgumentNullException.ThrowIfNull(scheduler);
            if (_action is null || _started || IsCompleted)
            {
                throw new InvalidOperationException();
            }
            _started = true;
            _scheduler = scheduler;
            try { scheduler.QueueTask(this); }
            catch (Exception exception)
            {
                var failure = new TaskSchedulerException(exception);
                TrySetException(failure);
                _exceptionTracker?.Observe();
                throw failure;
            }
        }

        internal void StartFromFactory(TaskScheduler scheduler, bool tryInline = false)
        {
            _started = true;
            _scheduler = scheduler;
            try
            {
                if (!tryInline || !scheduler.TryRunInline(this, previouslyQueued: false))
                    scheduler.QueueTask(this);
            }
            catch (Exception exception)
            {
                var failure = new TaskSchedulerException(exception);
                TrySetException(failure);
                _exceptionTracker?.Observe();
                throw failure;
            }
        }

        public void RunSynchronously() => RunSynchronously(TaskScheduler.Current);

        public void RunSynchronously(TaskScheduler scheduler)
        {
            ArgumentNullException.ThrowIfNull(scheduler);
            if (_action is null || _started || IsCompleted)
            {
                throw new InvalidOperationException();
            }

            _started = true;
            _scheduler = scheduler;
            bool inlined;
            try { inlined = scheduler.TryRunInline(this, previouslyQueued: false); }
            catch (Exception exception)
            {
                var failure = new TaskSchedulerException(exception);
                TrySetException(failure);
                _exceptionTracker?.Observe();
                throw failure;
            }
            if (!inlined)
            {
                // Queue-and-block would deadlock a reactor. Leave an unexecuted
                // task restartable so its caller can Start and await it instead.
                if (!_enteredExecution && !IsCompleted)
                {
                    _scheduler = null;
                    _started = false;
                }
                throw new PlatformNotSupportedException("The scheduler declined synchronous execution. Start and await the task instead.");
            }
        }

        internal bool ExecuteEntry()
        {
            if (_enteredExecution || IsCompleted)
                return false;
            // Lazy continuations deliberately have no token registration. Check
            // on dispatch, without canceling an already-running delegate.
            if (_cancellationToken.IsCancellationRequested)
            {
                CancelFromToken();
                return true;
            }
            _enteredExecution = true;
            var context = _capturedContext;
            _capturedContext = null;
            var previousTask = s_currentTask;
            s_currentTask = this;
            try
            {
                if (context is null)
                    ExecuteAction();
                else
                    Threading.ExecutionContext.Run(context, static state => ((Task)state!).ExecuteAction(), this);
            }
            finally
            {
                s_currentTask = previousTask;
            }
            return true;
        }

        protected virtual void ExecuteAction()
        {
            if (IsCompleted)
            {
                return;
            }
            var previousTask = s_currentTask;
            s_currentTask = this;
            try
            {
                if (_action is Action action)
                {
                    action();
                }
                else
                {
                    ((Action<object?>)_action!)(_asyncState);
                }
                TrySetResult();
            }
            catch (OperationCanceledException exception)
            {
                if (_cancellationToken.IsCancellationRequested &&
                    exception.CancellationToken == _cancellationToken)
                {
                    TrySetCanceled(exception);
                }
                else
                {
                    TrySetException(exception);
                }
            }
            catch (Exception exception)
            {
                TrySetException(exception);
            }
            finally
            {
                s_currentTask = previousTask;
            }
        }

        private void CancelFromToken()
        {
            if (!IsCompleted && !_enteredExecution)
            {
                TrySetCanceled(new TaskCanceledException(
                    message: null,
                    innerException: null,
                    _cancellationToken));
            }
        }

        internal virtual bool TrySetResult() => CompleteWithResult(forceAsyncContinuations: false);

        private protected bool CompleteWithResult(bool forceAsyncContinuations)
        {
            if (_status != 0)
            {
                return false;
            }
            if (DeferForAttachedChildren(1, null, false))
            {
                return true;
            }
            _status = 1;
            _cancellationRegistration.Dispose();
            _cancellationRegistration = default;
            ClearExecutionReferences();
            NotifyParentOfCompletion();
            DispatchContinuation(forceAsyncContinuations);
            return true;
        }

        internal void SetResult() =>
            EnsureCompletion(TrySetResult());

        internal bool TrySetException(Exception exception) =>
            TrySetException(exception, aggregateContainer: false);

        internal bool TrySetException(
            Exception exception,
            bool aggregateContainer,
            bool forceAsyncContinuations = false)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }
            if (_status != 0)
            {
                return false;
            }
            if (DeferForAttachedChildren(2, exception, aggregateContainer))
            {
                return true;
            }
            _exception = exception;
            _exceptionIsAggregateContainer = aggregateContainer;
            _exceptionTracker = new TaskExceptionTracker(this, exception, aggregateContainer);
            _status = 2;
            _cancellationRegistration.Dispose();
            _cancellationRegistration = default;
            ClearExecutionReferences();
            NotifyParentOfCompletion();
            DispatchContinuation(forceAsyncContinuations);
            return true;
        }

        internal void SetException(Exception exception) =>
            EnsureCompletion(TrySetException(exception));

        internal bool TrySetCanceled(
            Exception exception,
            bool forceAsyncContinuations = false)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }
            if (_status != 0)
            {
                return false;
            }
            if (DeferForAttachedChildren(3, exception, false))
            {
                return true;
            }
            _exception = exception;
            if (exception is OperationCanceledException cancellation)
            {
                _cancellationToken = cancellation.CancellationToken;
            }
            _status = 3;
            _cancellationRegistration.Dispose();
            _cancellationRegistration = default;
            ClearExecutionReferences();
            NotifyParentOfCompletion();
            DispatchContinuation(forceAsyncContinuations);
            return true;
        }

        internal void SetCanceled(Exception exception) =>
            EnsureCompletion(TrySetCanceled(exception));

        // A JavaScript import's task completes in the call that brings its promise's result into the module, after which
        // the host runs the module's event loop in the same reaction. Its continuations are queued, not run inside that
        // call, so the code after the await runs as the loop's work: still inside the promise's reaction, and counted in
        // the turn's 30 ms batch, so a Task.Yield after the batch has run returns to the browser. Run inline, that code
        // would run before the batch began, and a Task.Yield after it would run as the batch's first item.
        internal void SetResultForJavaScriptInterop() =>
            EnsureCompletion(CompleteWithResult(forceAsyncContinuations: true));

        internal void SetCanceledForJavaScriptInterop() =>
            EnsureCompletion(TrySetCanceled(new TaskCanceledException(), forceAsyncContinuations: true));

        // A rejected JavaScript promise faults its task with the exception for the reason it rejected with.
        internal void SetExceptionForJavaScriptInterop() =>
            EnsureCompletion(TrySetException(
                System.Runtime.InteropServices.JavaScript.JSHostError.TakeFailure(),
                aggregateContainer: false,
                forceAsyncContinuations: true));

        // As upstream's WrappedTryRunInline (InternalWaitCore, WaitAllCore, GetResultCore): a wait with no timeout and no
        // cancellation first runs this task on the waiting thread if it is still queued to its scheduler. A wait that
        // would still block afterwards throws, .NET 11's rule for one thread. True when the task is complete.
        internal bool TryCompleteInlineForWait()
        {
            if (!IsCompleted && ExecutingTaskScheduler is { } scheduler)
            {
                try
                {
                    scheduler.TryRunInline(this, previouslyQueued: true);
                }
                catch (Exception exception)
                {
                    throw new TaskSchedulerException(exception);
                }
            }
            return IsCompleted;
        }

        // A task that ran to completion has no exception to observe or throw; anything else takes the full check.
        // Inlined at every level, as Task<T>.GetResult.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void GetVoidResult()
        {
            if (_status != 1)
            {
                GetVoidResult(suppressThrowing: false);
            }
        }


        internal void GetVoidResult(bool suppressThrowing)
        {
            if (!IsCompleted && !TryCompleteInlineForWait())
            {
                throw new PlatformNotSupportedException();
            }
            if (_exception != null)
            {
                _exceptionTracker?.Observe();
                if (!suppressThrowing)
                {
                    Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(
                        _exceptionIsAggregateContainer &&
                        _exception is AggregateException aggregate &&
                        aggregate.InnerExceptions.Count != 0
                        ? aggregate.InnerExceptions[0]
                        : _exception);
                }
            }
        }

        private AggregateException ObserveException(
            Exception exception,
            bool aggregateContainer)
        {
            _exceptionTracker?.Observe();
            return aggregateContainer && exception is AggregateException aggregate
                ? aggregate
                : new AggregateException(exception);
        }

        // Upstream's GetExceptions and ThrowIfExceptional: a faulted task's exceptions, or a
        // new TaskCanceledException for a canceled one when asked, in the AggregateException
        // that Result throws; awaiting rethrows the exceptions unwrapped instead.
        private AggregateException? GetExceptions(bool includeTaskCanceledExceptions)
        {
            if (IsFaulted && _exception is not null)
            {
                return ObserveException(_exception, _exceptionIsAggregateContainer);
            }
            return includeTaskCanceledExceptions && IsCanceled
                ? new AggregateException(new TaskCanceledException(this))
                : null;
        }

        internal void ThrowIfExceptional(bool includeTaskCanceledExceptions)
        {
            var exception = GetExceptions(includeTaskCanceledExceptions);
            if (exception is not null)
            {
                // As upstream: a fault the parent itself observes through Wait or Result is handled, not added to the
                // parent's exceptions.
                if (_parent is not null && _parent == s_currentTask)
                {
                    _exceptionObservedByParent = true;
                }

                throw exception;
            }
        }

        private void DispatchContinuation(bool forceAsynchronous = false)
        {
            var continuations = _continuations;
            _continuations = null;
            if (continuations is null)
            {
                return;
            }

            forceAsynchronous |=
                (_creationOptions & TaskCreationOptions.RunContinuationsAsynchronously) != 0;
            foreach (var continuation in continuations)
            {
                continuation.Run(this, !forceAsynchronous);
            }
        }

        internal virtual void ClearExecutionReferences()
        {
            _capturedContext = null;
            _continuationActivation?.Detach();
            _continuationActivation = null;
        }

        internal void ExecuteAsCurrent(Action action)
        {
            var previousTask = s_currentTask;
            s_currentTask = this;
            try
            {
                action();
            }
            finally
            {
                s_currentTask = previousTask;
            }
        }

        private static void ExecuteWithoutCurrentTask(Action action)
        {
            var previousTask = s_currentTask;
            s_currentTask = null;
            try
            {
                action();
            }
            finally
            {
                s_currentTask = previousTask;
            }
        }

        private sealed class ContinuationRegistration : TaskContinuation
        {
            private Action? _continuation;
            private Threading.SynchronizationContext? _synchronizationContext;
            private TaskScheduler? _scheduler;
            private Threading.ExecutionContext? _executionContext;
            private readonly bool _runAsynchronously;
            private readonly bool _clearCurrentTask;

            internal ContinuationRegistration(
                Action continuation,
                bool continueOnCapturedContext,
                bool flowExecutionContext,
                bool runAsynchronously,
                bool clearCurrentTask,
                bool captureSchedulerExecutionContext)
            {
                _continuation = continuation;
                _runAsynchronously = runAsynchronously;
                _clearCurrentTask = clearCurrentTask;

                if (continueOnCapturedContext)
                {
                    var currentContext = Threading.SynchronizationContext.Current;
                    if (currentContext is not null &&
                        currentContext.GetType() != typeof(Threading.SynchronizationContext))
                    {
                        _synchronizationContext = currentContext;
                    }
                    else
                    {
                        var currentScheduler = InternalCurrentScheduler;
                        if (currentScheduler is not null && !currentScheduler.IsDefaultScheduler)
                        {
                            _scheduler = currentScheduler;
                        }
                    }
                }

                if (flowExecutionContext ||
                    captureSchedulerExecutionContext && _scheduler is not null)
                {
                    _executionContext = Threading.ExecutionContext.Capture();
                }
            }

            internal bool RequiresAsynchronousDispatch =>
                _runAsynchronously || _synchronizationContext is not null || _scheduler is not null;

            internal override void Run(Task antecedent, bool allowInline)
            {
                if (allowInline && !RequiresAsynchronousDispatch)
                    InvokeWithoutSchedulerTask();
                else
                    Schedule();
            }

            internal void Schedule()
            {
                var synchronizationContext = _synchronizationContext;
                if (synchronizationContext is not null)
                {
                    _synchronizationContext = null;
                    synchronizationContext.Post(
                        static state => ((ContinuationRegistration)state!).InvokeWithoutSchedulerTask(),
                        this);
                    return;
                }

                var scheduler = _scheduler;
                if (scheduler is not null)
                {
                    _scheduler = null;
                    ScheduleAwaitContinuation(scheduler, InvokeCore);
                    return;
                }

                PlatformServices.Scheduler.Post(InvokeWithoutSchedulerTask);
            }

            private void InvokeWithoutSchedulerTask()
            {
                if (_clearCurrentTask)
                    ExecuteWithoutCurrentTask(InvokeCore);
                else
                    InvokeCore();
            }

            internal void InvokeCore()
            {
                var continuation = _continuation;
                if (continuation is null)
                {
                    return;
                }

                _continuation = null;
                _synchronizationContext = null;
                _scheduler = null;
                var executionContext = _executionContext;
                _executionContext = null;
                if (executionContext is null)
                {
                    continuation();
                    return;
                }

                Threading.ExecutionContext.Run(
                    executionContext,
                    static state => ((Action)state!).Invoke(),
                    continuation);
            }
        }

        private sealed class AwaitContinuationTask : Task
        {
            private Action? _continuation;

            internal AwaitContinuationTask(Action continuation)
                : base(state: null, TaskCreationOptions.DenyChildAttach) =>
                _continuation = continuation;

            internal void Schedule(TaskScheduler scheduler)
            {
                _scheduler = scheduler;
                _started = true;
                try
                {
                    scheduler.QueueTask(this);
                }
                catch (Exception exception)
                {
                    _continuation = null;
                    TrySetException(new TaskSchedulerException(exception));
                }
            }

            protected override void ExecuteAction()
            {
                var continuation = _continuation;
                _continuation = null;
                try
                {
                    continuation!();
                    TrySetResult();
                }
                catch (OperationCanceledException exception)
                {
                    TrySetCanceled(exception);
                }
                catch (Exception exception)
                {
                    TrySetException(exception);
                }
            }
        }

        public static void WaitAll(params Task[] tasks) => WaitAll(tasks, Threading.Timeout.Infinite, default);

        public static bool WaitAll(Task[] tasks, TimeSpan timeout) =>
            WaitAll(tasks, Threading.WaitHandle.ToTimeoutMilliseconds(timeout), default);

        public static bool WaitAll(Task[] tasks, int millisecondsTimeout) => WaitAll(tasks, millisecondsTimeout, default);

        public static void WaitAll(Task[] tasks, Threading.CancellationToken cancellationToken) =>
            WaitAll(tasks, Threading.Timeout.Infinite, cancellationToken);

        public static bool WaitAll(Task[] tasks, int millisecondsTimeout, Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            ArgumentOutOfRangeException.ThrowIfLessThan(millisecondsTimeout, -1);
            return WaitAllCore(tasks, millisecondsTimeout, cancellationToken);
        }

        // As upstream's: a list or an array is waited on in place, any other sequence after copying it.
        public static void WaitAll(Collections.Generic.IEnumerable<Task> tasks, Threading.CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(tasks);
            ReadOnlySpan<Task> span =
                tasks is Collections.Generic.List<Task> list ? Runtime.InteropServices.CollectionsMarshal.AsSpan(list) :
                tasks is Task[] array ? array :
                Runtime.InteropServices.CollectionsMarshal.AsSpan(new Collections.Generic.List<Task>(tasks));
            WaitAllCore(span, Threading.Timeout.Infinite, cancellationToken);
        }

        public static void WaitAll(params ReadOnlySpan<Task> tasks) =>
            WaitAllCore(tasks, Threading.Timeout.Infinite, default);

        private static bool WaitAllCore(ReadOnlySpan<Task> tasks, int millisecondsTimeout, Threading.CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var allCompleted = true;
            for (var index = tasks.Length - 1; index >= 0; index--)
            {
                var task = tasks[index];
                if (task is null)
                {
                    throw new ArgumentException("The tasks array included at least one null element.", nameof(tasks));
                }
                // As upstream's WaitAllCore: with no timeout and no cancellation, a task still queued runs inline.
                if (!task.IsCompleted &&
                    (millisecondsTimeout != Threading.Timeout.Infinite || cancellationToken.CanBeCanceled || !task.TryCompleteInlineForWait()))
                {
                    allCompleted = false;
                }
            }
            // Match upstream timeout behavior: do not propagate completed faults
            // while some tasks are still pending. No host wait service is available.
            if (!allCompleted)
            {
                if (millisecondsTimeout == 0) return false;
                throw new PlatformNotSupportedException("Task.WaitAll on incomplete tasks requires host blocking, which is not available on this NetWasm platform.");
            }
            Collections.Generic.List<Exception>? exceptions = null;
            foreach (var task in tasks)
            {
                if (task.Exception is { } fault)
                {
                    exceptions ??= new Collections.Generic.List<Exception>();
                    exceptions.AddRange(fault.InnerExceptions);
                }
                else if (task.IsCanceled)
                {
                    exceptions ??= new Collections.Generic.List<Exception>();
                    exceptions.Add(new TaskCanceledException(task));
                }
            }
            if (exceptions is not null) throw new AggregateException(exceptions);
            return true;
        }

        public static int WaitAny(params Task[] tasks) => WaitAny(tasks, Threading.Timeout.Infinite, default);

        public static int WaitAny(Task[] tasks, TimeSpan timeout) =>
            WaitAny(tasks, Threading.WaitHandle.ToTimeoutMilliseconds(timeout), default);

        public static int WaitAny(Task[] tasks, Threading.CancellationToken cancellationToken) =>
            WaitAny(tasks, Threading.Timeout.Infinite, cancellationToken);

        public static int WaitAny(Task[] tasks, int millisecondsTimeout) =>
            WaitAny(tasks, millisecondsTimeout, default);

        public static int WaitAny(Task[] tasks, int millisecondsTimeout, Threading.CancellationToken cancellationToken)
        {
            // Preserve upstream validation and first-completed selection. Only
            // the host-blocking portion is unavailable in this profile.
            ArgumentNullException.ThrowIfNull(tasks);
            ArgumentOutOfRangeException.ThrowIfLessThan(millisecondsTimeout, -1);
            cancellationToken.ThrowIfCancellationRequested();
            var completedIndex = -1;
            for (var index = 0; index < tasks.Length; index++)
            {
                var task = tasks[index];
                if (task is null)
                {
                    throw new ArgumentException("The tasks array included at least one null element.", nameof(tasks));
                }
                if (completedIndex == -1 && task.IsCompleted)
                {
                    completedIndex = index;
                }
            }
            if (completedIndex == -1 && tasks.Length != 0 && millisecondsTimeout != 0)
            {
                throw new PlatformNotSupportedException("Task.WaitAny on incomplete tasks requires host blocking, which is not available on this NetWasm platform.");
            }
            return completedIndex;
        }

        public void Wait() => Wait(Threading.Timeout.Infinite, default);

        public void Wait(Threading.CancellationToken cancellationToken) =>
            Wait(Threading.Timeout.Infinite, cancellationToken);

        public bool Wait(int millisecondsTimeout) => Wait(millisecondsTimeout, default);

        public bool Wait(TimeSpan timeout) =>
            Wait(Threading.WaitHandle.ToTimeoutMilliseconds(timeout), default);

        public bool Wait(TimeSpan timeout, Threading.CancellationToken cancellationToken) =>
            Wait(Threading.WaitHandle.ToTimeoutMilliseconds(timeout), cancellationToken);

        // Retain upstream completion/error ordering and nonblocking polling.
        // This profile has no host blocking wait for an incomplete task.
        public bool Wait(int millisecondsTimeout, Threading.CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(millisecondsTimeout, -1);
            if (IsCompletedSuccessfully)
            {
                return true;
            }
            if (!IsCompleted)
            {
                if (millisecondsTimeout == 0)
                {
                    return false;
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (millisecondsTimeout != Threading.Timeout.Infinite || cancellationToken.CanBeCanceled || !TryCompleteInlineForWait())
                {
                    throw new PlatformNotSupportedException("Task.Wait on an incomplete task requires host blocking, which is not available on this NetWasm platform.");
                }
            }
            if (IsCanceled)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new AggregateException(new TaskCanceledException(this));
            }
            if (Exception is { } exception)
            {
                throw exception;
            }
            return true;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        // As upstream's disposal contract: disposing a completed task marks it disposed (its wait handle then throws
        // ObjectDisposedException) and releases the completion event if one was handed out.
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                // As upstream: a cached task ignores Dispose, before the completion check.
                if (_doNotDispose)
                {
                    return;
                }

                if (!IsCompleted)
                {
                    throw new InvalidOperationException("A task may only be disposed if it is in a completion state (RanToCompletion, Faulted or Canceled).");
                }

                _disposed = true;
                s_releaseCompletionEvent?.Invoke(this);
            }
        }

        private static void EnsureCompletion(bool completed)
        {
            if (!completed)
            {
                throw new InvalidOperationException();
            }
        }
    }

    public partial class Task<T> : Task
    {
        public new static TaskFactory<T> Factory { get; } = new TaskFactory<T>();
        internal T _result = default!;

        internal Task()
            : base()
        {
        }

        // As upstream's Task<TResult>(TResult result): already run to completion with the result.
        internal Task(T result)
            : base(ranToCompletion: true) => _result = result;

        internal Task(object? state, TaskCreationOptions creationOptions)
            : base(state, creationOptions)
        {
        }

        public Task(Func<T> function)
            : this(function, default, TaskCreationOptions.None)
        {
        }

        public Task(Func<T> function, Threading.CancellationToken cancellationToken)
            : this(function, cancellationToken, TaskCreationOptions.None)
        {
        }

        public Task(
            Func<T> function,
            Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions)
            : base(function, null, cancellationToken, creationOptions)
        {
            _function = function ?? throw new ArgumentNullException(nameof(function));
            _functionState = null;
        }

        public Task(Func<T> function, TaskCreationOptions creationOptions)
            : this(function, default, creationOptions)
        {
        }

        public Task(Func<object?, T> function, object? state)
            : this(function, state, default, TaskCreationOptions.None)
        {
        }

        public Task(
            Func<object?, T> function,
            object? state,
            Threading.CancellationToken cancellationToken)
            : this(function, state, cancellationToken, TaskCreationOptions.None)
        {
        }

        public Task(
            Func<object?, T> function,
            object? state,
            TaskCreationOptions creationOptions)
            : this(function, state, default, creationOptions)
        {
        }

        public Task(
            Func<object?, T> function,
            object? state,
            Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions)
            : base(function, state, cancellationToken, creationOptions)
        {
            _function = function ?? throw new ArgumentNullException(nameof(function));
            _functionState = state;
        }

        internal Task(Delegate function, object? state, Threading.CancellationToken cancellationToken,
            TaskCreationOptions creationOptions, bool queuedByRuntime)
            : base(function, state, cancellationToken, creationOptions, queuedByRuntime)
        {
            _function = function;
            _functionState = state;
        }

        private Delegate? _function;
        private object? _functionState;

        public T Result
        {
            get
            {
                if (!IsCompleted && !TryCompleteInlineForWait())
                {
                    throw new PlatformNotSupportedException();
                }
                if (!IsCompletedSuccessfully)
                {
                    ThrowIfExceptional(includeTaskCanceledExceptions: true);
                }
                return _result;
            }
        }

        public static Task<T> FromResult(T result)
            => Task.FromResult(result);

        public static new Task<T> FromException(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException();
            }
            var task = new Task<T>();
            task.SetException(exception);
            return task;
        }

        public static new Task<T> FromCanceled(Threading.CancellationToken cancellationToken)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                throw new ArgumentOutOfRangeException();
            }
            var task = new Task<T>();
            task.SetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
            return task;
        }

        public new global::System.Runtime.CompilerServices.TaskAwaiter<T> GetAwaiter() => new(this);

        [Intrinsic]
        public new ConfiguredTaskAwaitable<T> ConfigureAwait(bool continueOnCapturedContext) =>
            new(new global::System.Runtime.CompilerServices.TaskAwaiter<T>(this), continueOnCapturedContext);

        [Intrinsic]
        public new ConfiguredTaskAwaitable<T> ConfigureAwait(ConfigureAwaitOptions options)
        {
            const ConfigureAwaitOptions validOptions =
                ConfigureAwaitOptions.ContinueOnCapturedContext |
                ConfigureAwaitOptions.ForceYielding;
            if ((options & ~validOptions) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options));
            }

            return new ConfiguredTaskAwaitable<T>(
                new global::System.Runtime.CompilerServices.TaskAwaiter<T>(this),
                options);
        }

        internal bool TrySetResult(T result)
        {
            if (IsCompleted)
            {
                return false;
            }
            _result = result;
            base.TrySetResult();
            return true;
        }

        internal void SetResult(T result)
        {
            if (!TrySetResult(result))
            {
                throw new InvalidOperationException();
            }
        }

        // As Task.SetResultForJavaScriptInterop: the import's continuations run as the event loop's queued work.
        internal void SetResultForJavaScriptInterop(T result)
        {
            if (IsCompleted)
            {
                throw new InvalidOperationException();
            }
            _result = result;
            if (!CompleteWithResult(forceAsyncContinuations: true))
            {
                throw new InvalidOperationException();
            }
        }

        protected override void ExecuteAction()
        {
            if (IsCompleted)
            {
                return;
            }
            try
            {
                var result = default(T)!;
                ExecuteAsCurrent(() => result = _function is Func<T> function
                    ? function()
                    : ((Func<object?, T>)_function!)(_functionState));
                TrySetResult(result);
            }
            catch (OperationCanceledException exception)
            {
                if (CancellationToken.IsCancellationRequested &&
                    exception.CancellationToken == CancellationToken)
                {
                    TrySetCanceled(exception);
                }
                else
                {
                    TrySetException(exception);
                }
            }
            catch (Exception exception)
            {
                TrySetException(exception);
            }
        }

        // A task that ran to completion has its result and no exception; anything else takes the full check. Inlined at
        // every level, as upstream's TaskAwaiter.ValidateEnd, so a faulted await throws from no deeper a frame.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal T GetResult()
        {
            return IsCompletedSuccessfully ? _result : GetResultCore();
        }

        // Returns the result itself: the caller then holds nothing over this call, so its completed path enters no root
        // frame and saves no register for the path that calls this.
        private T GetResultCore()
        {
            if (!IsCompleted && !TryCompleteInlineForWait())
            {
                throw new PlatformNotSupportedException();
            }
            if (IsFaulted || IsCanceled)
            {
                base.GetVoidResult();
            }
            return _result;
        }

        public new Task<T> WaitAsync(Threading.CancellationToken cancellationToken)
        {
            if (IsCompleted)
            {
                return this;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }
            var completion = new TaskCompletionSource<T>();
            CancellationTokenRegistration registration = default;
            void CompleteFromSource()
            {
                if (completion.Task.IsCompleted)
                {
                    return;
                }
                if (IsFaulted)
                {
                    GetVoidResult(suppressThrowing: true);
                    completion.TrySetException(
                        _exception!,
                        ExceptionIsAggregateContainer);
                }
                else if (IsCanceled)
                {
                    completion.TrySetCanceled(CancellationToken);
                }
                else
                {
                    completion.TrySetResult(_result);
                }
                registration.Dispose();
            }
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.UnsafeRegister(
                    static state =>
                    {
                        var cancellation =
                            ((TaskCompletionSource<T>, Threading.CancellationToken))state!;
                        cancellation.Item1.TrySetCanceled(cancellation.Item2);
                    },
                    (completion, cancellationToken));
            }
            OnCompleted(CompleteFromSource, continueOnCapturedContext: false);
            return completion.Task;
        }

        public new Task<T> WaitAsync(TimeSpan timeout) =>
            WaitAsync(timeout, default(Threading.CancellationToken));

        public new Task<T> WaitAsync(TimeSpan timeout, TimeProvider timeProvider) =>
            WaitAsync(timeout, timeProvider, default);

        public new Task<T> WaitAsync(
            TimeSpan timeout,
            TimeProvider timeProvider,
            Threading.CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);
            if (ReferenceEquals(timeProvider, TimeProvider.System))
            {
                return WaitAsync(timeout, cancellationToken);
            }

            var milliseconds = Task.DelayMilliseconds(timeout);
            if (IsCompleted)
            {
                return this;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }
            if (milliseconds == 0)
            {
                return FromException(new TimeoutException());
            }

            var completion = new TaskCompletionSource<T>();
            Threading.ITimer? timer = null;
            CancellationTokenRegistration registration = default;
            void CompleteFromSource()
            {
                if (completion.Task.IsCompleted)
                {
                    return;
                }
                timer?.Dispose();
                timer = null;
                registration.Dispose();
                if (IsFaulted)
                {
                    GetVoidResult(suppressThrowing: true);
                    completion.TrySetException(
                        _exception!,
                        ExceptionIsAggregateContainer);
                }
                else if (IsCanceled)
                {
                    completion.TrySetCanceled(CancellationToken);
                }
                else
                {
                    completion.TrySetResult(_result);
                }
            }
            void Cancel()
            {
                timer?.Dispose();
                timer = null;
                completion.TrySetCanceled(cancellationToken);
            }
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.UnsafeRegister(
                    _ => Cancel(),
                    null);
            }
            OnCompleted(CompleteFromSource, continueOnCapturedContext: false);
            if (milliseconds >= 0 && !completion.Task.IsCompleted)
            {
                using (Threading.ExecutionContext.SuppressFlowWhileCreatingTimer())
                {
                    timer = timeProvider.CreateTimer(
                        _ =>
                        {
                            timer = null;
                            registration.Dispose();
                            completion.TrySetException(new TimeoutException());
                        },
                        null,
                        TimeSpan.FromMilliseconds(milliseconds),
                        Timeout.InfiniteTimeSpan);
                }
            }
            return completion.Task;
        }

        public new Task<T> WaitAsync(TimeSpan timeout, Threading.CancellationToken cancellationToken)
        {
            var milliseconds = Task.DelayMilliseconds(timeout);
            if (IsCompleted)
            {
                return this;
            }
            if (cancellationToken.IsCancellationRequested)
            {
                return FromCanceled(cancellationToken);
            }
            if (milliseconds == 0)
            {
                return FromException(new TimeoutException());
            }
            var completion = new TaskCompletionSource<T>();
            IPlatformSchedule? scheduled = null;
            CancellationTokenRegistration registration = default;
            void CompleteFromSource()
            {
                if (completion.Task.IsCompleted)
                {
                    return;
                }
                scheduled?.Cancel();
                scheduled = null;
                registration.Dispose();
                if (IsFaulted)
                {
                    GetVoidResult(suppressThrowing: true);
                    completion.TrySetException(
                        _exception!,
                        ExceptionIsAggregateContainer);
                }
                else if (IsCanceled)
                {
                    completion.TrySetCanceled(CancellationToken);
                }
                else
                {
                    completion.TrySetResult(_result);
                }
            }
            void Cancel()
            {
                scheduled?.Cancel();
                scheduled = null;
                completion.TrySetCanceled(cancellationToken);
            }
            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.UnsafeRegister(
                    _ => Cancel(),
                    null);
            }
            OnCompleted(CompleteFromSource, continueOnCapturedContext: false);
            if (milliseconds >= 0 && !completion.Task.IsCompleted)
            {
                scheduled = PlatformServices.Scheduler.Schedule(
                    () =>
                    {
                        scheduled = null;
                        registration.Dispose();
                        completion.TrySetException(new TimeoutException());
                    },
                    checked((ulong)milliseconds * 1_000_000));
            }
            return completion.Task;
        }

    }

    // As upstream's internal Task<VoidTaskResult>: the result type of a task with no result.
    internal readonly struct VoidTaskResult
    {
    }

    [AsyncMethodBuilder(typeof(AsyncValueTaskMethodBuilder))]
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public readonly struct ValueTask : IEquatable<ValueTask>
    {
        private readonly Task? _task;
        private readonly IValueTaskSource? _source;
        private readonly short _token;

        // What an await subscribes on and its token, for a runtime-async suspension that holds them rather than the
        // value task (RuntimeAsync.HoldValueTask). Inlined, so a suspension's reads of them stay field reads.
        internal object? Subscribable
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (object?)_source ?? _task;
        }

        internal short SubscriptionToken
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _token;
        }

        // As upstream's DangerousCreateFromTypedValueTask, which reinterprets the typed value task's object.
        // NetWasm's ValueTask keeps typed and untyped sources apart, so a successful one yields a completed
        // ValueTask (consuming its result, as awaiting it would) and any other goes through AsTask.
        internal static ValueTask DangerousCreateFromTypedValueTask<TResult>(ValueTask<TResult> valueTask)
        {
            if (valueTask.IsCompletedSuccessfully)
            {
                _ = valueTask.Result;
                return default;
            }
            return new ValueTask(valueTask.AsTask());
        }

        [Intrinsic]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask(Task task)
        {
            if (task == null)
            {
                throw new ArgumentNullException();
            }
            _task = task;
            _source = null;
            _token = 0;
        }

        // Checked before any field is stored, as upstream does: a store through `?? throw` keeps the value task's
        // address across the check, and an inlined constructor's value task then stays in memory.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask(IValueTaskSource source, short token)
        {
            if (source == null)
            {
                throw new ArgumentNullException();
            }
            _source = source;
            _token = token;
            _task = null;
        }

        public bool IsCompleted
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source != null
                ? _source.GetStatus(_token) != ValueTaskSourceStatus.Pending
                : _task == null || _task.IsCompleted;
        }
        public bool IsCompletedSuccessfully
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source != null
                ? _source.GetStatus(_token) == ValueTaskSourceStatus.Succeeded
                : _task == null || _task.IsCompletedSuccessfully;
        }
        public bool IsFaulted => _source != null
            ? _source.GetStatus(_token) == ValueTaskSourceStatus.Faulted
            : _task != null && _task.IsFaulted;
        public bool IsCanceled => _source != null
            ? _source.GetStatus(_token) == ValueTaskSourceStatus.Canceled
            : _task != null && _task.IsCanceled;

        public static ValueTask CompletedTask
        {
            [Intrinsic]
            get => default;
        }

        [Intrinsic]
        public static ValueTask<TResult> FromResult<TResult>(TResult result) => new(result);

        public static ValueTask FromCanceled(Threading.CancellationToken cancellationToken) =>
            new(Task.FromCanceled(cancellationToken));

        public static ValueTask<TResult> FromCanceled<TResult>(Threading.CancellationToken cancellationToken) =>
            new(Task<TResult>.FromCanceled(cancellationToken));

        public static ValueTask FromException(Exception exception) =>
            new(Task.FromException(exception));

        public static ValueTask<TResult> FromException<TResult>(Exception exception) =>
            new(Task<TResult>.FromException(exception));

        public override int GetHashCode() =>
            (_source?.GetHashCode() ?? _task?.GetHashCode() ?? 0) ^ _token;

        public override bool Equals(object? obj) => obj is ValueTask other && Equals(other);

        public bool Equals(ValueTask other) =>
            ReferenceEquals(_task, other._task) &&
            ReferenceEquals(_source, other._source) &&
            _token == other._token;

        public static bool operator ==(ValueTask left, ValueTask right) => left.Equals(right);

        public static bool operator !=(ValueTask left, ValueTask right) => !left.Equals(right);

        public global::System.Runtime.CompilerServices.ValueTaskAwaiter GetAwaiter() => new(this);

        [Intrinsic]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ConfiguredValueTaskAwaitable ConfigureAwait(bool continueOnCapturedContext) =>
            new(new global::System.Runtime.CompilerServices.ValueTaskAwaiter(this), continueOnCapturedContext);

        public ValueTask Preserve() => _source == null ? this : new ValueTask(AsTask());

        [Intrinsic]
        public Task AsTask() => _source == null ? _task ?? Task.CompletedTask : GetTaskForValueTaskSource(_source, _token);

        // The source's task, apart from AsTask as upstream keeps it, so AsTask inlines (static, so the value task's
        // address stays in its caller): its outcome now if it has one, or a task its completion completes.
        private static Task GetTaskForValueTaskSource(IValueTaskSource source, short token)
        {
            var status = source.GetStatus(token);
            if (status != ValueTaskSourceStatus.Pending)
            {
                try
                {
                    source.GetResult(token);
                    return Task.CompletedTask;
                }
                catch (OperationCanceledException exception)
                {
                    var canceled = new Task();
                    canceled.SetCanceled(exception);
                    return canceled;
                }
                catch (Exception exception)
                {
                    return Task.FromException(exception);
                }
            }

            var completion = new ValueTaskSourceCompletion(source, token);
            source.OnCompleted(
                static state => ((ValueTaskSourceCompletion)state!).Complete(),
                completion,
                token,
                ValueTaskSourceOnCompletedFlags.None);
            return completion.Task;
        }

        private sealed class ValueTaskSourceCompletion
        {
            private readonly IValueTaskSource _source;
            private readonly short _token;
            private readonly TaskCompletionSource _completion = new();

            internal ValueTaskSourceCompletion(IValueTaskSource source, short token)
            {
                _source = source;
                _token = token;
            }

            internal Task Task => _completion.Task;

            internal void Complete()
            {
                try
                {
                    _source.GetResult(_token);
                    _completion.TrySetResult();
                }
                catch (OperationCanceledException exception)
                {
                    _completion.TrySetCanceled(exception);
                }
                catch (Exception exception)
                {
                    _completion.TrySetException(exception);
                }
            }
        }

        internal void OnCompleted(
            Action continuation,
            bool continueOnCapturedContext = true,
            bool flowExecutionContext = false)
        {
            if (_source != null)
            {
                _source.OnCompleted(
                    static state => ((Action)state!).Invoke(),
                    continuation,
                    _token,
                    (continueOnCapturedContext
                        ? ValueTaskSourceOnCompletedFlags.UseSchedulingContext
                        : ValueTaskSourceOnCompletedFlags.None) |
                    (flowExecutionContext
                        ? ValueTaskSourceOnCompletedFlags.FlowExecutionContext
                        : ValueTaskSourceOnCompletedFlags.None));
                return;
            }
            if (_task == null)
            {
                PlatformServices.Scheduler.Post(continuation);
                return;
            }
            _task.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext);
        }

        // Inlined, as upstream inlines Result: it reads only this value task's fields, so its address goes no further
        // than those reads.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void GetResult()
        {
            if (_source != null)
            {
                _source.GetResult(_token);
                return;
            }
            _task?.GetVoidResult();
        }
    }

    [AsyncMethodBuilder(typeof(AsyncValueTaskMethodBuilder<>))]
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]
    public readonly struct ValueTask<T> : IEquatable<ValueTask<T>>
    {
        private readonly T _result;
        private readonly Task<T>? _task;
        private readonly IValueTaskSource<T>? _source;
        private readonly short _token;

        // What an await subscribes on and its token, for a runtime-async suspension that holds them rather than the
        // value task (RuntimeAsync.HoldValueTask). Inlined, so a suspension's reads of them stay field reads.
        internal object? Subscribable
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (object?)_source ?? _task;
        }

        internal short SubscriptionToken
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _token;
        }

        [Intrinsic]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask(T result)
        {
            _result = result;
            _task = null;
            _source = null;
            _token = 0;
        }

        [Intrinsic]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask(Task<T> task)
        {
            if (task == null)
            {
                throw new ArgumentNullException();
            }
            _result = default!;
            _task = task;
            _source = null;
            _token = 0;
        }

        // Checked before any field is stored, as upstream does (see ValueTask's).
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask(IValueTaskSource<T> source, short token)
        {
            if (source == null)
            {
                throw new ArgumentNullException();
            }
            _source = source;
            _token = token;
            _result = default!;
            _task = null;
        }

        public bool IsCompleted
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source != null
                ? _source.GetStatus(_token) != ValueTaskSourceStatus.Pending
                : _task == null || _task.IsCompleted;
        }
        public bool IsCompletedSuccessfully
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source != null
                ? _source.GetStatus(_token) == ValueTaskSourceStatus.Succeeded
                : _task == null || _task.IsCompletedSuccessfully;
        }
        public bool IsFaulted => _source != null
            ? _source.GetStatus(_token) == ValueTaskSourceStatus.Faulted
            : _task != null && _task.IsFaulted;
        public bool IsCanceled => _source != null
            ? _source.GetStatus(_token) == ValueTaskSourceStatus.Canceled
            : _task != null && _task.IsCanceled;

        public T Result
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetResult();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public global::System.Runtime.CompilerServices.ValueTaskAwaiter<T> GetAwaiter() => new(this);

        [Intrinsic]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ConfiguredValueTaskAwaitable<T> ConfigureAwait(bool continueOnCapturedContext) =>
            new(new global::System.Runtime.CompilerServices.ValueTaskAwaiter<T>(this), continueOnCapturedContext);

        public ValueTask<T> Preserve() => _source == null ? this : new ValueTask<T>(AsTask());

        [Intrinsic]
        public Task<T> AsTask() => _source == null ? _task ?? Task<T>.FromResult(_result) : GetTaskForValueTaskSource(_source, _token);

        // The source's task, apart from AsTask as upstream keeps it, so AsTask inlines (static, so the value task's
        // address stays in its caller): its outcome now if it has one, or a task its completion completes.
        private static Task<T> GetTaskForValueTaskSource(IValueTaskSource<T> source, short token)
        {
            var status = source.GetStatus(token);
            if (status != ValueTaskSourceStatus.Pending)
            {
                try
                {
                    return Task<T>.FromResult(source.GetResult(token));
                }
                catch (OperationCanceledException exception)
                {
                    var canceled = new Task<T>();
                    canceled.SetCanceled(exception);
                    return canceled;
                }
                catch (Exception exception)
                {
                    return Task<T>.FromException(exception);
                }
            }

            var completion = new ValueTaskSourceCompletion(source, token);
            source.OnCompleted(
                static state => ((ValueTaskSourceCompletion)state!).Complete(),
                completion,
                token,
                ValueTaskSourceOnCompletedFlags.None);
            return completion.Task;
        }

        public override int GetHashCode() =>
            _source != null || _task != null
                ? (_source?.GetHashCode() ?? _task!.GetHashCode()) ^ _token
                : global::System.Collections.Generic.EqualityComparer<T>.Default.GetHashCode(_result!);

        public override bool Equals(object? obj) => obj is ValueTask<T> other && Equals(other);

        public bool Equals(ValueTask<T> other) =>
            _source != null || other._source != null || _task != null || other._task != null
                ? ReferenceEquals(_source, other._source) &&
                  ReferenceEquals(_task, other._task) &&
                  _token == other._token
                : global::System.Collections.Generic.EqualityComparer<T>.Default.Equals(_result, other._result);

        public static bool operator ==(ValueTask<T> left, ValueTask<T> right) => left.Equals(right);

        public static bool operator !=(ValueTask<T> left, ValueTask<T> right) => !left.Equals(right);

        public override string ToString()
        {
            if (!IsCompletedSuccessfully)
            {
                return string.Empty;
            }
            if (_task != null)
            {
                return _task.Result?.ToString() ?? string.Empty;
            }
            if (_source != null)
            {
                return GetResult()?.ToString() ?? string.Empty;
            }
            return _result?.ToString() ?? string.Empty;
        }

        private sealed class ValueTaskSourceCompletion
        {
            private readonly IValueTaskSource<T> _source;
            private readonly short _token;
            private readonly TaskCompletionSource<T> _completion = new();

            internal ValueTaskSourceCompletion(IValueTaskSource<T> source, short token)
            {
                _source = source;
                _token = token;
            }

            internal Task<T> Task => _completion.Task;

            internal void Complete()
            {
                try
                {
                    _completion.TrySetResult(_source.GetResult(_token));
                }
                catch (OperationCanceledException exception)
                {
                    _completion.TrySetCanceled(exception);
                }
                catch (Exception exception)
                {
                    _completion.TrySetException(exception);
                }
            }
        }

        public static implicit operator ValueTask<T>(T result) => new(result);

        public static implicit operator ValueTask<T>(Task<T> task) => new(task);

        internal void OnCompleted(
            Action continuation,
            bool continueOnCapturedContext = true,
            bool flowExecutionContext = false)
        {
            if (_source != null)
            {
                _source.OnCompleted(
                    static state => ((Action)state!).Invoke(),
                    continuation,
                    _token,
                    (continueOnCapturedContext
                        ? ValueTaskSourceOnCompletedFlags.UseSchedulingContext
                        : ValueTaskSourceOnCompletedFlags.None) |
                    (flowExecutionContext
                        ? ValueTaskSourceOnCompletedFlags.FlowExecutionContext
                        : ValueTaskSourceOnCompletedFlags.None));
                return;
            }
            if (_task == null)
            {
                PlatformServices.Scheduler.Post(continuation);
                return;
            }
            _task.OnCompleted(
                continuation,
                continueOnCapturedContext,
                flowExecutionContext);
        }

        // Inlined, as upstream inlines Result: it reads only this value task's fields, so its address goes no further
        // than those reads.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal T GetResult() => _source != null
            ? _source.GetResult(_token)
            : _task == null ? _result : _task.GetResult();
    }

}

namespace System.Threading.Tasks
{
    using System.Collections.Generic;

    internal sealed class TaskExceptionTracker
    {
        private readonly Task _task;
        private readonly Exception _exception;
        private readonly bool _aggregateContainer;
        private bool _observed;

        internal TaskExceptionTracker(Task task, Exception exception, bool aggregateContainer)
        {
            _task = task;
            _exception = exception ?? throw new ArgumentNullException(nameof(exception));
            _aggregateContainer = aggregateContainer;
        }

        // As upstream's TaskExceptionHolder.MarkAsHandled: an observed fault has nothing left to report, so its finalizer
        // is suppressed and the collector forgets the tracker, instead of keeping every awaited fault registered until
        // the tracker is collected and its finalizer runs.
        internal void Observe()
        {
            if (!_observed)
            {
                _observed = true;
                GC.SuppressFinalize(this);
            }
        }

        ~TaskExceptionTracker()
        {
            if (_observed)
            {
                return;
            }
            if (TaskScheduler.UnobservedPublisher is { } publish)
            {
                publish(this);
            }
            else
            {
                TaskDiagnostics.ReportUnobservedException();
            }
        }

        internal static void Publish(TaskExceptionTracker tracker)
        {
            // Like the desktop holder, retain the Task until publication so
            // the event has its real sender. The collector supports this
            // finalizable cycle; a weak sender could already have vanished.
            // Do not use Task.Exception: that would mark the fault observed.
            var aggregate = tracker._aggregateContainer && tracker._exception is AggregateException container
                ? container
                : new AggregateException(tracker._exception);
            var args = new UnobservedTaskExceptionEventArgs(aggregate);
            try { TaskScheduler.PublishUnobservedTaskException(tracker._task, args); }
            catch
            {
                // User callbacks must not escape a finalizer. Preserve the
                // reactor's nonterminating fault-reporting policy for both
                // callback failures and the original unobserved exception.
                TaskDiagnostics.ReportUnobservedException();
            }
            if (!args.Observed && !tracker._observed)
                TaskDiagnostics.ReportUnobservedException();
        }
    }

    internal static class TaskDiagnostics
    {
        // A runtime intrinsic that writes one line to stderr. Naming the
        // exception would bring type-name and message formatting into every
        // asynchronous application (issue #128); a
        // TaskScheduler.UnobservedTaskException handler receives it instead.
        internal static void ReportUnobservedException()
        {
        }
    }

    // Unsealed, as upstream declares it: types such as System.Net.Http's MessageProcessingHandler derive from it.
    public class TaskCompletionSource
    {
        private readonly Task _task;

        public TaskCompletionSource()
            : this(TaskCreationOptions.None)
        {
        }

        public TaskCompletionSource(Threading.Tasks.TaskCreationOptions creationOptions)
        {
            ValidateCreationOptions(creationOptions);
            _task = new Task((object?)null, creationOptions);
        }

        public TaskCompletionSource(object? state)
            : this(state, TaskCreationOptions.None)
        {
        }

        public TaskCompletionSource(object? state, TaskCreationOptions creationOptions)
        {
            ValidateCreationOptions(creationOptions);
            _task = new Task(state, creationOptions);
        }

        public Task Task => _task;
        public void SetResult() => _task.SetResult();
        public void SetException(Exception exception) => _task.SetException(exception);
        public void SetException(IEnumerable<Exception> exceptions) =>
            EnsureSetException(exceptions);
        public void SetCanceled() => _task.SetCanceled(new TaskCanceledException());
        public void SetCanceled(Threading.CancellationToken cancellationToken) =>
            _task.SetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
        public void SetFromTask(Task completedTask)
        {
            if (!TrySetFromTask(completedTask))
            {
                throw new InvalidOperationException();
            }
        }
        public bool TrySetResult() => _task.TrySetResult();
        public bool TrySetException(Exception exception) => _task.TrySetException(exception);
        public bool TrySetException(IEnumerable<Exception> exceptions) =>
            _task.TrySetException(
                TaskCompletionSourceExceptionValidation.CreateAggregate(exceptions),
                aggregateContainer: true);
        public bool TrySetCanceled() => _task.TrySetCanceled(new TaskCanceledException());
        public bool TrySetCanceled(Threading.CancellationToken cancellationToken) =>
            _task.TrySetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
        public bool TrySetFromTask(Task completedTask)
        {
            ArgumentNullException.ThrowIfNull(completedTask);
            if (!completedTask.IsCompleted)
            {
                throw new ArgumentException(System.SR.Task_MustBeCompleted, nameof(completedTask));
            }
            return CompleteFromTask(completedTask);
        }
        internal bool TrySetCanceled(Exception exception) => _task.TrySetCanceled(exception);
        internal bool TrySetException(Exception exception, bool aggregateContainer) =>
            _task.TrySetException(exception, aggregateContainer);

        private bool CompleteFromTask(Task task)
        {
            if (task.IsFaulted)
            {
                // Like desktop TrySetFromTask, reading a fault observes the
                // source even when the destination is already completed.
                task.GetVoidResult(suppressThrowing: true);
                return TrySetException(
                    task._exception!,
                    task.ExceptionIsAggregateContainer);
            }
            return task.IsCanceled
                ? TrySetCanceled(task.CancellationToken)
                : TrySetResult();
        }

        // As upstream's promise-style Task: a TaskCompletionSource's task may attach to a parent and may run its
        // continuations asynchronously, and nothing else.
        private static void ValidateCreationOptions(TaskCreationOptions options)
        {
            if ((options & ~(TaskCreationOptions.AttachedToParent | TaskCreationOptions.RunContinuationsAsynchronously)) != 0)
            {
                throw new ArgumentOutOfRangeException("creationOptions");
            }
        }

        private void EnsureSetException(IEnumerable<Exception> exceptions)
        {
            if (!TrySetException(exceptions))
            {
                throw new InvalidOperationException();
            }
        }
    }

    // Unsealed, as upstream declares it: types such as System.Net.Http's MessageProcessingHandler derive from it.
    public class TaskCompletionSource<T>
    {
        private readonly Task<T> _task;

        public TaskCompletionSource()
            : this(TaskCreationOptions.None)
        {
        }

        public TaskCompletionSource(Threading.Tasks.TaskCreationOptions creationOptions)
        {
            ValidateCreationOptions(creationOptions);
            _task = new Task<T>((object?)null, creationOptions);
        }

        public TaskCompletionSource(object? state)
            : this(state, TaskCreationOptions.None)
        {
        }

        public TaskCompletionSource(object? state, TaskCreationOptions creationOptions)
        {
            ValidateCreationOptions(creationOptions);
            _task = new Task<T>(state, creationOptions);
        }

        public Task<T> Task => _task;
        public void SetResult(T result) => _task.SetResult(result);
        public void SetException(Exception exception) => _task.SetException(exception);
        public void SetException(IEnumerable<Exception> exceptions) =>
            EnsureSetException(exceptions);
        public void SetCanceled() => _task.SetCanceled(new TaskCanceledException());
        public void SetCanceled(Threading.CancellationToken cancellationToken) =>
            _task.SetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
        public void SetFromTask(Task<T> completedTask)
        {
            if (!TrySetFromTask(completedTask))
            {
                throw new InvalidOperationException();
            }
        }
        public bool TrySetResult(T result) => _task.TrySetResult(result);
        public bool TrySetException(Exception exception) => _task.TrySetException(exception);
        public bool TrySetException(IEnumerable<Exception> exceptions) =>
            _task.TrySetException(
                TaskCompletionSourceExceptionValidation.CreateAggregate(exceptions),
                aggregateContainer: true);
        public bool TrySetCanceled() => _task.TrySetCanceled(new TaskCanceledException());
        public bool TrySetCanceled(Threading.CancellationToken cancellationToken) =>
            _task.TrySetCanceled(new TaskCanceledException(
                message: null,
                innerException: null,
                cancellationToken));
        public bool TrySetFromTask(Task<T> completedTask)
        {
            ArgumentNullException.ThrowIfNull(completedTask);
            if (!completedTask.IsCompleted)
            {
                throw new ArgumentException(System.SR.Task_MustBeCompleted, nameof(completedTask));
            }
            return CompleteFromTask(completedTask);
        }
        internal bool TrySetCanceled(Exception exception) => _task.TrySetCanceled(exception);
        internal bool TrySetException(Exception exception, bool aggregateContainer) =>
            _task.TrySetException(exception, aggregateContainer);

        private bool CompleteFromTask(Task<T> task)
        {
            if (task.IsFaulted)
            {
                // Like desktop TrySetFromTask, reading a fault observes the
                // source even when the destination is already completed.
                task.GetVoidResult(suppressThrowing: true);
                return TrySetException(
                    task._exception!,
                    task.ExceptionIsAggregateContainer);
            }
            return task.IsCanceled
                ? TrySetCanceled(task.CancellationToken)
                : TrySetResult(task._result);
        }

        // As upstream's promise-style Task: a TaskCompletionSource's task may attach to a parent and may run its
        // continuations asynchronously, and nothing else.
        private static void ValidateCreationOptions(TaskCreationOptions options)
        {
            if ((options & ~(TaskCreationOptions.AttachedToParent | TaskCreationOptions.RunContinuationsAsynchronously)) != 0)
            {
                throw new ArgumentOutOfRangeException("creationOptions");
            }
        }

        private void EnsureSetException(IEnumerable<Exception> exceptions)
        {
            if (!TrySetException(exceptions))
            {
                throw new InvalidOperationException();
            }
        }
    }

    internal static class TaskCompletionSourceExceptionValidation
    {
        internal static AggregateException CreateAggregate(
            IEnumerable<Exception> exceptions)
        {
            ArgumentNullException.ThrowIfNull(exceptions);
            var defensiveCopy = new List<Exception>();
            foreach (var exception in exceptions)
            {
                if (exception is null)
                {
                    throw new ArgumentException(System.SR.TaskCompletionSourceT_TrySetException_NullException, nameof(exceptions));
                }
                defensiveCopy.Add(exception);
            }
            if (defensiveCopy.Count == 0)
            {
                throw new ArgumentException(System.SR.TaskCompletionSourceT_TrySetException_NoExceptions, nameof(exceptions));
            }
            return new AggregateException(defensiveCopy);
        }
    }
}
