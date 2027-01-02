// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// NetWasm's runtime implementation of Delegate and MulticastDelegate (the CoreCLR and Mono runtimes have their own).
// The delegate types themselves are upstream's, in Action.cs and EventHandler.cs.
using System.Runtime.CompilerServices;

namespace System
{
    public abstract partial class Delegate : ICloneable
    {
        // These fields are part of the compiler/runtime delegate ABI. A leaf
        // stores its target and method ID. A multicast delegate stores a flat
        // leaf array and the active prefix length.
        private object? _target = null;
        internal int MethodId = 0;
        private Delegate?[]? _invocationList = null;
        private int _invocationCount = 0;

        public object? Target
        {
            // As native AOT's, the object behind a delegate over a native function is not its target.
            get => _invocationList is null
                ? Runtime.InteropServices.NativeFunctionPointerWrapper.CanExist() &&
                    _target is Runtime.InteropServices.NativeFunctionPointerWrapper ? null :
                    _target is Linq.Expressions.MethodGroupTarget group ? group.Target : _target
                : _invocationList[_invocationCount - 1]!.Target;
        }

        public virtual object Clone() =>
            DelegateRuntime.Clone(this) ?? throw new OutOfMemoryException();

        // The compiler calls DelegateMetadata.DynamicInvoke when the call site names the delegate's
        // type. Through Delegate the type is known only at run time, so only what one fixed signature
        // runs is supported: a parameterless Action, and a parameterless Func whose result is a
        // reference, which variance makes a Func<object?>. Any other needs its type's Invoke metadata.
        protected virtual object? DynamicInvokeImpl(object?[]? args)
        {
            if (this is not Action and not Func<object?>)
            {
                throw Runtime.CompilerServices.DelegateMetadata.UnknownDelegateType();
            }
            if (args is { Length: not 0 })
            {
                throw new Reflection.TargetParameterCountException("Parameter count mismatch.");
            }
            try
            {
                if (this is Action action)
                {
                    action();
                    return null;
                }
                return ((Func<object?>)this)();
            }
            catch (Exception exception)
            {
                throw new Reflection.TargetInvocationException(exception);
            }
        }

        public object? DynamicInvoke(params object?[]? args) => DynamicInvokeImpl(args);

        public static Delegate? Combine(Delegate? a, Delegate? b)
        {
            if (a is null) return b;
            return a.CombineImpl(b);
        }

        public static Delegate? Combine(params Delegate?[]? delegates) =>
            Combine((ReadOnlySpan<Delegate?>)delegates);

        public static Delegate? Combine(params ReadOnlySpan<Delegate?> delegates)
        {
            Delegate? result = delegates.IsEmpty ? null : delegates[0];
            for (var index = 1; index < delegates.Length; index++)
            {
                result = Combine(result, delegates[index]);
            }
            return result;
        }

        protected virtual Delegate CombineImpl(Delegate? d)
        {
            if (d is null)
            {
                return this;
            }
            if (GetType() != d.GetType())
            {
                throw new ArgumentException();
            }

            var valueList = d._invocationList;
            var valueCount = valueList is null ? 1 : d._invocationCount;
            if (_invocationList is null)
            {
                var result = new Delegate?[1 + valueCount];
                result[0] = this;
                CopyInvocationList(d, result, 1);
                return NewMulticastDelegate(result, result.Length);
            }

            var resultCount = _invocationCount + valueCount;
            var resultList = _invocationList;
            if (resultCount <= resultList.Length &&
                TrySetInvocationList(resultList, _invocationCount, d))
            {
                return NewMulticastDelegate(resultList, resultCount);
            }

            var capacity = resultList.Length;
            while (capacity < resultCount)
            {
                capacity = checked(capacity * 2);
            }
            var copy = new Delegate?[capacity];
            Array.Copy(resultList, copy, _invocationCount);
            CopyInvocationList(d, copy, _invocationCount);
            return NewMulticastDelegate(copy, resultCount);
        }

        public static Delegate? Remove(Delegate? source, Delegate? value)
        {
            if (source is null) return null;
            if (value is null) return source;
            if (source.GetType() != value.GetType())
            {
                throw new ArgumentException();
            }
            return source.RemoveImpl(value);
        }

        protected virtual Delegate? RemoveImpl(Delegate? d)
        {
            if (d is null)
            {
                return this;
            }

            var valueList = d._invocationList;
            if (valueList is null)
            {
                if (_invocationList is null)
                {
                    return Equals(d) ? null : this;
                }

                for (var index = _invocationCount - 1; index >= 0; index--)
                {
                    if (!d.Equals(_invocationList[index]))
                    {
                        continue;
                    }
                    if (_invocationCount == 2)
                    {
                        return _invocationList[1 - index];
                    }
                    return NewMulticastDelegate(
                        DeleteFromInvocationList(_invocationList, index, 1),
                        _invocationCount - 1);
                }
                return this;
            }

            if (_invocationList is null)
            {
                return this;
            }

            var valueCount = d._invocationCount;
            for (var index = _invocationCount - valueCount; index >= 0; index--)
            {
                if (!EqualInvocationLists(_invocationList, valueList, index, valueCount))
                {
                    continue;
                }

                var remaining = _invocationCount - valueCount;
                if (remaining == 0)
                {
                    return null;
                }
                if (remaining == 1)
                {
                    return _invocationList[index != 0 ? 0 : _invocationCount - 1];
                }
                return NewMulticastDelegate(
                    DeleteFromInvocationList(_invocationList, index, valueCount),
                    remaining);
            }
            return this;
        }

        public static Delegate? RemoveAll(Delegate? source, Delegate? value)
        {
            Delegate? previous;
            do
            {
                previous = source;
                source = Remove(source, value);
            } while (source != previous);
            return source;
        }

        public Delegate[] GetInvocationList()
        {
            if (_invocationList is null)
            {
                return [this];
            }

            var result = new Delegate[_invocationCount];
            for (var index = 0; index < result.Length; index++)
            {
                result[index] = _invocationList[index]!;
            }
            return result;
        }

        public bool HasSingleTarget
        {
            get => _invocationList is null;
        }

        internal object GetTargetForSingleCastInstanceDelegate() => _target!;

        // What a delegate over one native function holds its pointer in; null for any other delegate.
        internal Runtime.InteropServices.NativeFunctionPointerWrapper? GetNativeFunctionPointerWrapper() =>
            _invocationList is null ? _target as Runtime.InteropServices.NativeFunctionPointerWrapper : null;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Delegate? d1, Delegate? d2)
        {
            if (d2 is null) return d1 is null;
            return ReferenceEquals(d1, d2) || d2.Equals(d1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Delegate? d1, Delegate? d2) => !(d1 == d2);

        public override bool Equals(object? obj)
        {
            if (obj is not Delegate other || GetType() != other.GetType()) return false;
            if (ReferenceEquals(this, other)) return true;

            if (_invocationList is null)
            {
                return other._invocationList is null &&
                    MethodId == other.MethodId &&
                    (ReferenceEquals(_target, other._target) ||
                        // Only a program whose expression trees make delegates of method groups has such a target.
                        _target is Linq.Expressions.MethodGroupTarget group && group.Equals(other._target));
            }
            if (other._invocationList is null ||
                _invocationCount != other._invocationCount)
            {
                return false;
            }
            for (var index = 0; index < _invocationCount; index++)
            {
                if (!_invocationList[index]!.Equals(other._invocationList[index]))
                {
                    return false;
                }
            }
            return true;
        }

        public override int GetHashCode()
        {
            if (_invocationList is null)
            {
                return MethodId * 13 +
                    (_target is Linq.Expressions.MethodGroupTarget group
                        ? group.GetHashCode()
                        : Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_target)) * 17;
            }

            var hash = 0;
            for (var index = 0; index < _invocationCount; index++)
            {
                hash = hash * 33 + _invocationList[index]!.GetHashCode();
            }
            return hash;
        }

        internal Delegate? TryGetAt(int index)
        {
            if (_invocationList is null) return index == 0 ? this : null;
            return (uint)index < (uint)_invocationCount
                ? _invocationList[index]
                : null;
        }

        public struct InvocationListEnumerator<TDelegate> where TDelegate : Delegate
        {
            private readonly Delegate? _delegate;
            private int _index;
            private TDelegate? _current;

            internal InvocationListEnumerator(TDelegate? value)
            {
                _delegate = value;
                _index = -1;
            }

            public TDelegate Current
            {
                get => _current!;
            }
            public bool MoveNext()
            {
                var index = _index + 1;
                _current = (TDelegate?)_delegate?.TryGetAt(index);
                if (_current is null) return false;
                _index = index;
                return true;
            }
            public InvocationListEnumerator<TDelegate> GetEnumerator() => this;
        }

        public static InvocationListEnumerator<TDelegate> EnumerateInvocationList<TDelegate>(TDelegate? d)
            where TDelegate : Delegate => new(d);

        private Delegate NewMulticastDelegate(Delegate?[] invocationList, int invocationCount)
        {
            var result = DelegateRuntime.Clone(this) ?? throw new OutOfMemoryException();
            result._target = null;
            result.MethodId = 0;
            result._invocationList = invocationList;
            result._invocationCount = invocationCount;
            return result;
        }

        private static void CopyInvocationList(
            Delegate value,
            Delegate?[] destination,
            int destinationIndex)
        {
            if (value._invocationList is null)
            {
                destination[destinationIndex] = value;
                return;
            }
            // One copy of the whole list: an element store into a Delegate[]
            // that is not known to be exactly that would test each element.
            Array.Copy(value._invocationList, 0, destination, destinationIndex, value._invocationCount);
        }

        private static bool TrySetInvocationList(
            Delegate?[] destination,
            int destinationIndex,
            Delegate value)
        {
            if (value._invocationList is null)
            {
                return TrySetSlot(destination, destinationIndex, value);
            }
            for (var index = 0; index < value._invocationCount; index++)
            {
                if (!TrySetSlot(
                    destination,
                    destinationIndex + index,
                    value._invocationList[index]!))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool TrySetSlot(Delegate?[] destination, int index, Delegate value)
        {
            if (destination[index] is null)
            {
                destination[index] = value;
                return true;
            }
            return destination[index]!.Equals(value);
        }

        private Delegate?[] DeleteFromInvocationList(
            Delegate?[] invocationList,
            int deleteIndex,
            int deleteCount)
        {
            var capacity = invocationList.Length;
            while (capacity / 2 >= _invocationCount - deleteCount)
            {
                capacity /= 2;
            }
            var result = new Delegate?[capacity];
            for (var index = 0; index < deleteIndex; index++)
            {
                result[index] = invocationList[index];
            }
            for (var index = deleteIndex + deleteCount;
                 index < _invocationCount;
                 index++)
            {
                result[index - deleteCount] = invocationList[index];
            }
            return result;
        }

        private static bool EqualInvocationLists(
            Delegate?[] left,
            Delegate?[] right,
            int start,
            int count)
        {
            for (var index = 0; index < count; index++)
            {
                if (!left[start + index]!.Equals(right[index])) return false;
            }
            return true;
        }
    }

    internal static class DelegateRuntime
    {
        [Runtime.CompilerServices.MethodImpl(
            Runtime.CompilerServices.MethodImplOptions.InternalCall)]
        internal static extern Delegate? Clone(Delegate value);
    }

    public abstract partial class MulticastDelegate : Delegate
    {
        public sealed override bool Equals(object? obj) => base.Equals(obj);
        public sealed override int GetHashCode() => base.GetHashCode();

        // Delegate already composes flat invocation lists; MulticastDelegate seals those
        // operations as upstream does without changing the delegate layout.
        protected sealed override Delegate CombineImpl(Delegate? follow) => base.CombineImpl(follow);
        protected sealed override Delegate? RemoveImpl(Delegate? value) => base.RemoveImpl(value);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(MulticastDelegate? d1, MulticastDelegate? d2) =>
            (Delegate?)d1 == d2;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(MulticastDelegate? d1, MulticastDelegate? d2) =>
            (Delegate?)d1 != d2;
    }
}
