// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626

using System.Runtime.CompilerServices;

namespace System.Runtime.InteropServices
{
    public static class MemoryMarshal
    {
        public static Span<T> CreateSpan<T>(ref T reference, int length) => new Span<T>(ref reference, length);
        public static ReadOnlySpan<T> CreateReadOnlySpan<T>(ref readonly T reference, int length) =>
            new ReadOnlySpan<T>(ref Unsafe.AsRef(in reference), length);

        public static ref T GetReference<T>(Span<T> span) => ref span._reference;
        public static ref T GetReference<T>(ReadOnlySpan<T> span) => ref span._reference;

        public static Span<TTo> Cast<TFrom, TTo>(Span<TFrom> span) where TFrom : struct where TTo : struct =>
            new Span<TTo>(ref Unsafe.As<TFrom, TTo>(ref span._reference), CastLength<TFrom, TTo>(span.Length));

        public static ReadOnlySpan<TTo> Cast<TFrom, TTo>(ReadOnlySpan<TFrom> span) where TFrom : struct where TTo : struct =>
            new ReadOnlySpan<TTo>(ref Unsafe.As<TFrom, TTo>(ref span._reference), CastLength<TFrom, TTo>(span.Length));

        public static Span<byte> AsBytes<T>(Span<T> span) where T : struct => Cast<T, byte>(span);
        public static ReadOnlySpan<byte> AsBytes<T>(ReadOnlySpan<T> span) where T : struct => Cast<T, byte>(span);

        // The elements that fit in the same bytes.
        private static int CastLength<TFrom, TTo>(int length)
        {
            RefuseReferences<TFrom>();
            RefuseReferences<TTo>();
            return checked((int)((ulong)(uint)length * (uint)Unsafe.SizeOf<TFrom>() / (uint)Unsafe.SizeOf<TTo>()));
        }

        public static T Read<T>(ReadOnlySpan<byte> source) where T : struct
        {
            if (!TryRead(source, out T value)) TrapRuntime.Trap();
            return value;
        }

        public static unsafe bool TryRead<T>(ReadOnlySpan<byte> source, out T value) where T : struct
        {
            var fits = Holds<T>(source.Length);
            value = fits ? Unsafe.As<byte, T>(ref GetReference(source)) : default;
            return fits;
        }

        public static void Write<T>(Span<byte> destination, in T value) where T : struct
        {
            if (!TryWrite(destination, in value)) TrapRuntime.Trap();
        }

        public static bool TryWrite<T>(Span<byte> destination, in T value) where T : struct
        {
            if (!Holds<T>(destination.Length)) return false;
            Unsafe.As<byte, T>(ref GetReference(destination)) = value;
            return true;
        }

        private static bool Holds<T>(int length)
        {
            RefuseReferences<T>();
            return length >= Unsafe.SizeOf<T>();
        }

        private static void RefuseReferences<T>()
        {
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) TrapRuntime.Trap();
        }

        // Of an empty array too, a reference that no element is at.
        public static extern ref T GetArrayDataReference<T>(T[] array);
    }
}
