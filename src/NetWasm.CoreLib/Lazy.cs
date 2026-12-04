// Portions derived from dotnet/runtime System.Private.CoreLib at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace System.Threading
{
    // Thread-safety modes are retained for source and metadata compatibility.
    // NetWasm executes managed code on one reactor thread, so no monitor or
    // atomic publication path is needed by the implementation.
    public enum LazyThreadSafetyMode
    {
        None = 0,
        PublicationOnly = 1,
        ExecutionAndPublication = 2,
    }
}

namespace System
{
    [DebuggerTypeProxy(typeof(LazyDebugView<>))]
    [DebuggerDisplay("ThreadSafetyMode = {Mode}, IsValueCreated = {IsValueCreated}, IsValueFaulted = {IsValueFaulted}, Value = {ValueForDebugDisplay}")]
    public class Lazy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>
    {
        private readonly LazyThreadSafetyMode _mode;
        private Func<T>? _factory;
        private T? _value;
        private ExceptionDispatchInfo? _exception;
        private bool _isValueCreated;
        private bool _initializing;

        public Lazy()
            : this(null, LazyThreadSafetyMode.ExecutionAndPublication, true)
        {
        }

        public Lazy(T value)
        {
            _value = value;
            _isValueCreated = true;
            _mode = LazyThreadSafetyMode.ExecutionAndPublication;
        }

        public Lazy(Func<T> valueFactory)
            : this(valueFactory, LazyThreadSafetyMode.ExecutionAndPublication, false)
        {
        }

        public Lazy(bool isThreadSafe)
            : this(null, isThreadSafe ? LazyThreadSafetyMode.ExecutionAndPublication : LazyThreadSafetyMode.None, true)
        {
        }

        public Lazy(LazyThreadSafetyMode mode)
            : this(null, mode, true)
        {
        }

        public Lazy(Func<T> valueFactory, bool isThreadSafe)
            : this(valueFactory, isThreadSafe ? LazyThreadSafetyMode.ExecutionAndPublication : LazyThreadSafetyMode.None, false)
        {
        }

        public Lazy(Func<T> valueFactory, LazyThreadSafetyMode mode)
            : this(valueFactory, mode, false)
        {
        }

        private Lazy(Func<T>? valueFactory, LazyThreadSafetyMode mode, bool useDefaultConstructor)
        {
            if (mode is < LazyThreadSafetyMode.None or > LazyThreadSafetyMode.ExecutionAndPublication)
            {
                throw new ArgumentOutOfRangeException(nameof(mode), SR.Lazy_ctor_ModeInvalid);
            }
            if (!useDefaultConstructor && valueFactory is null)
            {
                throw new ArgumentNullException(nameof(valueFactory));
            }

            _factory = valueFactory;
            _mode = mode;
        }

        public bool IsValueCreated => _isValueCreated;

        // The debugger's view: none of these creates the value.
        internal T? ValueForDebugDisplay => _isValueCreated ? _value : default;

        internal LazyThreadSafetyMode? Mode => _isValueCreated ? null : _mode;

        internal bool IsValueFaulted => _exception is not null;

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        public T Value
        {
            get
            {
                if (_isValueCreated)
                {
                    return _value!;
                }
                if (_exception is not null)
                {
                    _exception.Throw();
                }
                return CreateValue();
            }
        }

        private T CreateValue()
        {
            if (_initializing)
            {
                var recursive = new InvalidOperationException(SR.Lazy_Value_RecursiveCallsToValue);
                if (_mode != LazyThreadSafetyMode.PublicationOnly)
                {
                    _exception = ExceptionDispatchInfo.Capture(recursive);
                }
                throw recursive;
            }

            _initializing = true;
            var factory = _factory;
            try
            {
                var value = factory is null ? CreateViaDefaultConstructor() : factory();
                _value = value;
                _isValueCreated = true;
                _factory = null;
                return value;
            }
            catch (Exception exception)
            {
                // As upstream, only a value factory's exception is cached; a failed parameterless
                // construction is tried again on the next access.
                if (_mode != LazyThreadSafetyMode.PublicationOnly && factory is not null)
                {
                    _factory = null;
                    _exception = ExceptionDispatchInfo.Capture(exception);
                }
                throw;
            }
            finally
            {
                _initializing = false;
            }
        }

        private static T CreateViaDefaultConstructor()
        {
            try
            {
                return Activator.CreateInstance<T>();
            }
            catch (MissingMethodException)
            {
                throw new MissingMemberException(SR.Lazy_CreateValue_NoParameterlessCtorForT);
            }
        }

        // Desktop's string? return: a value whose ToString returns null makes this null too. NetWasm's object.ToString
        // is annotated string (the nullable annotation parity item), so the override needs CS8764 suppressed.
#pragma warning disable CS8764
        public override string? ToString() => IsValueCreated
            ? Value!.ToString() // Throws NullReferenceException for a null value, as calling ToString on it does.
            : SR.Lazy_ToString_ValueNotCreated;
#pragma warning restore CS8764
    }

    public class Lazy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T, TMetadata> : Lazy<T>
    {
        private readonly TMetadata _metadata;

        public Lazy(Func<T> valueFactory, TMetadata metadata)
            : base(valueFactory) => _metadata = metadata;

        public Lazy(TMetadata metadata)
            : base() => _metadata = metadata;

        public Lazy(TMetadata metadata, bool isThreadSafe)
            : base(isThreadSafe) => _metadata = metadata;

        public Lazy(Func<T> valueFactory, TMetadata metadata, bool isThreadSafe)
            : base(valueFactory, isThreadSafe) => _metadata = metadata;

        public Lazy(TMetadata metadata, LazyThreadSafetyMode mode)
            : base(mode) => _metadata = metadata;

        public Lazy(Func<T> valueFactory, TMetadata metadata, LazyThreadSafetyMode mode)
            : base(valueFactory, mode) => _metadata = metadata;

        public TMetadata Metadata => _metadata;
    }

    /// <summary>A debugger view of the Lazy&lt;T&gt; that does not create its value.</summary>
    internal sealed class LazyDebugView<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] T>
    {
        private readonly Lazy<T> _lazy;

        public LazyDebugView(Lazy<T> lazy)
        {
            _lazy = lazy;
        }

        public bool IsValueCreated => _lazy.IsValueCreated;

        public T? Value => _lazy.ValueForDebugDisplay;

        public LazyThreadSafetyMode? Mode => _lazy.Mode;

        public bool IsValueFaulted => _lazy.IsValueFaulted;
    }
}
