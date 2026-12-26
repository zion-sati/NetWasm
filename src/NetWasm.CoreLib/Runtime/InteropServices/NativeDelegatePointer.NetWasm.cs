// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT
// The pointer native code calls a managed delegate through. It stands where Native AOT's PInvokeDelegateThunk does, which
// makes executable memory for each delegate. WebAssembly has none, so the pointer is a number no function has: the index of an
// entry in this table with the top bit set, which the functions the linker sends native calls through look for.

using System.Runtime.CompilerServices;

namespace System.Runtime.InteropServices
{
    internal sealed class NativeDelegatePointer
    {
        private struct Entry
        {
            // Weak: a pointer that native code holds does not keep its delegate alive, as on .NET.
            internal GCHandle Delegate;

            // The native function that calls a delegate of its type, which the compiler makes; zero when the entry is free.
            internal IntPtr Stub;

            internal int NextFree;
        }

        private const int None = -1;

        private static readonly ConditionalWeakTable<Delegate, NativeDelegatePointer> s_pointers = new();
        private static Entry[] s_entries = new Entry[4];
        private static int s_count;

        // Free entries are used again oldest first, so a call through a stale pointer is likelier to find its entry still free.
        private static int s_firstFree = None;
        private static int s_lastFree = None;

        private readonly int _index;

        private NativeDelegatePointer(Delegate target, IntPtr stub)
        {
            _index = TakeEntry();
            ref Entry entry = ref s_entries[_index];
            entry.Delegate = GCHandle.Alloc(target, GCHandleType.WeakTrackResurrection);
            entry.Stub = stub;
        }

        // The delegate and this object die together, and then its entry is free.
        ~NativeDelegatePointer()
        {
            ref Entry entry = ref s_entries[_index];
            entry.Delegate.Free();
            entry.Stub = IntPtr.Zero;
            entry.NextFree = None;
            if (s_lastFree == None)
            {
                s_firstFree = _index;
            }
            else
            {
                s_entries[s_lastFree].NextFree = _index;
            }
            s_lastFree = _index;
        }

        // Whether the program can make such a pointer: true, for which the compiler answers false in a program that never calls
        // Marshal.GetFunctionPointerForDelegate.
        internal static bool CanExist() => true;

        // For a delegate type whose signature native code can call as it is, the compiler gives this the body
        // `Of(target, stub)`. This one is what any other type gets.
        internal static IntPtr Create<TDelegate>(Delegate target) =>
            throw (typeof(TDelegate).IsGenericType
                ? new ArgumentException(SR.Argument_NeedNonGenericType, "delegate")
                : new PlatformNotSupportedException(SR.PlatformNotSupported_DelegateMarshalling));

        // The delegate a pointer stands for, or null for a function's pointer.
        internal static Delegate? Find(IntPtr pointer) => pointer < 0 ? DelegateOf(pointer) : null;

        // One pointer for a delegate, however often it is asked for.
        internal static IntPtr Of(Delegate target, IntPtr stub)
        {
            if (!s_pointers.TryGetValue(target, out NativeDelegatePointer? pointer))
            {
                pointer = new NativeDelegatePointer(target, stub);
                s_pointers.Add(target, pointer);
            }
            return pointer._index | TopBit;
        }

        // Native code asks this which function to call for a delegate's pointer.
        [UnmanagedCallersOnly]
        internal static IntPtr StubOf(IntPtr pointer)
        {
            int index = (int)(pointer & ~TopBit);
            IntPtr stub = (uint)index < (uint)s_count ? s_entries[index].Stub : IntPtr.Zero;
            return stub != IntPtr.Zero ? stub : throw Collected();
        }

        internal static Delegate DelegateOf(IntPtr pointer) =>
            s_entries[(int)(pointer & ~TopBit)].Delegate.Target as Delegate ?? throw Collected();

        private static IntPtr TopBit => IntPtr.MinValue;

        private static int TakeEntry()
        {
            int index = s_firstFree;
            if (index != None)
            {
                s_firstFree = s_entries[index].NextFree;
                if (s_firstFree == None)
                {
                    s_lastFree = None;
                }
                return index;
            }
            if (s_count == s_entries.Length)
            {
                Array.Resize(ref s_entries, s_count * 2);
            }
            return s_count++;
        }

        // Native AOT ends the process with this message. An exception that leaves a native callback does too, and adds no host
        // call to the program.
        private static InvalidOperationException Collected() => new(SR.Delegate_GarbageCollected);
    }
}
