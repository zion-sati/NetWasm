// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Cut down from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/Intrinsics/Vector128.cs
// NetWasm: the members of WebAssembly's 128 bits. nwc implements those that call themselves, one or a few instructions each.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Runtime.Intrinsics
{
    public static partial class Vector128
    {
        // One lane.
        [Intrinsic] public static T GetElement<T>(this Vector128<T> vector, int index) => GetElement(vector, index);
        [Intrinsic] public static Vector128<T> WithElement<T>(this Vector128<T> vector, int index, T value) => WithElement(vector, index, value);
        [Intrinsic] public static T ToScalar<T>(this Vector128<T> vector) => ToScalar(vector);

        // To and from memory, at any address.
        [Intrinsic] public static unsafe Vector128<T> Load<T>(T* source) => Load(source);
        [Intrinsic] public static Vector128<T> LoadUnsafe<T>(ref readonly T source) => LoadUnsafe(in source);
        [Intrinsic] public static Vector128<T> LoadUnsafe<T>(ref readonly T source, nuint elementOffset) => LoadUnsafe(in source, elementOffset);
        [Intrinsic] public static unsafe void Store<T>(this Vector128<T> source, T* destination) => Store(source, destination);
        [Intrinsic] public static void StoreUnsafe<T>(this Vector128<T> source, ref T destination) => StoreUnsafe(source, ref destination);
        [Intrinsic] public static void StoreUnsafe<T>(this Vector128<T> source, ref T destination, nuint elementOffset) => StoreUnsafe(source, ref destination, elementOffset);

        public static void CopyTo<T>(this Vector128<T> vector, T[] destination) => vector.CopyTo(new Span<T>(destination));

        public static void CopyTo<T>(this Vector128<T> vector, T[] destination, int startIndex) => vector.CopyTo(new Span<T>(destination).Slice(startIndex));

        public static void CopyTo<T>(this Vector128<T> vector, Span<T> destination)
        {
            if (!vector.TryCopyTo(destination)) TrapRuntime.Trap();
        }

        public static bool TryCopyTo<T>(this Vector128<T> vector, Span<T> destination)
        {
            if (destination.Length < Vector128<T>.Count) return false;
            vector.StoreUnsafe(ref MemoryMarshal.GetReference(destination));
            return true;
        }

        // Lanes in another order.
        [Intrinsic] public static Vector128<T> ZipLower<T>(Vector128<T> left, Vector128<T> right) => ZipLower(left, right);
        [Intrinsic] public static Vector128<T> ZipUpper<T>(Vector128<T> left, Vector128<T> right) => ZipUpper(left, right);
        [Intrinsic] public static Vector128<T> UnzipEven<T>(Vector128<T> left, Vector128<T> right) => UnzipEven(left, right);
        [Intrinsic] public static Vector128<T> UnzipOdd<T>(Vector128<T> left, Vector128<T> right) => UnzipOdd(left, right);
        [Intrinsic] public static Vector128<T> ConcatLowerLower<T>(Vector128<T> left, Vector128<T> right) => ConcatLowerLower(left, right);
        [Intrinsic] public static Vector128<T> ConcatLowerUpper<T>(Vector128<T> left, Vector128<T> right) => ConcatLowerUpper(left, right);
        [Intrinsic] public static Vector128<T> ConcatUpperLower<T>(Vector128<T> left, Vector128<T> right) => ConcatUpperLower(left, right);
        [Intrinsic] public static Vector128<T> ConcatUpperUpper<T>(Vector128<T> left, Vector128<T> right) => ConcatUpperUpper(left, right);
        public static (Vector128<T> Lower, Vector128<T> Upper) Zip<T>(Vector128<T> left, Vector128<T> right) => (ZipLower(left, right), ZipUpper(left, right));
        public static (Vector128<T> Even, Vector128<T> Odd) Unzip<T>(Vector128<T> left, Vector128<T> right) => (UnzipEven(left, right), UnzipOdd(left, right));
        [Intrinsic] public static Vector128<byte> Shuffle(Vector128<byte> vector, Vector128<byte> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<sbyte> Shuffle(Vector128<sbyte> vector, Vector128<sbyte> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<short> Shuffle(Vector128<short> vector, Vector128<short> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<ushort> Shuffle(Vector128<ushort> vector, Vector128<ushort> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<int> Shuffle(Vector128<int> vector, Vector128<int> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<uint> Shuffle(Vector128<uint> vector, Vector128<uint> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<float> Shuffle(Vector128<float> vector, Vector128<int> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<long> Shuffle(Vector128<long> vector, Vector128<long> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<ulong> Shuffle(Vector128<ulong> vector, Vector128<ulong> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<double> Shuffle(Vector128<double> vector, Vector128<long> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<nint> Shuffle(Vector128<nint> vector, Vector128<nint> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<nuint> Shuffle(Vector128<nuint> vector, Vector128<nuint> indices) => Shuffle(vector, indices);
        [Intrinsic] public static Vector128<byte> ShuffleNative(Vector128<byte> vector, Vector128<byte> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<sbyte> ShuffleNative(Vector128<sbyte> vector, Vector128<sbyte> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<short> ShuffleNative(Vector128<short> vector, Vector128<short> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<ushort> ShuffleNative(Vector128<ushort> vector, Vector128<ushort> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<int> ShuffleNative(Vector128<int> vector, Vector128<int> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<uint> ShuffleNative(Vector128<uint> vector, Vector128<uint> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<float> ShuffleNative(Vector128<float> vector, Vector128<int> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<long> ShuffleNative(Vector128<long> vector, Vector128<long> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<ulong> ShuffleNative(Vector128<ulong> vector, Vector128<ulong> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<double> ShuffleNative(Vector128<double> vector, Vector128<long> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<nint> ShuffleNative(Vector128<nint> vector, Vector128<nint> indices) => ShuffleNative(vector, indices);
        [Intrinsic] public static Vector128<nuint> ShuffleNative(Vector128<nuint> vector, Vector128<nuint> indices) => ShuffleNative(vector, indices);

        // Lanes of another width.
        [Intrinsic] public static Vector128<ushort> WidenLower(Vector128<byte> source) => WidenLower(source);
        [Intrinsic] public static Vector128<short> WidenLower(Vector128<sbyte> source) => WidenLower(source);
        [Intrinsic] public static Vector128<int> WidenLower(Vector128<short> source) => WidenLower(source);
        [Intrinsic] public static Vector128<uint> WidenLower(Vector128<ushort> source) => WidenLower(source);
        [Intrinsic] public static Vector128<long> WidenLower(Vector128<int> source) => WidenLower(source);
        [Intrinsic] public static Vector128<ulong> WidenLower(Vector128<uint> source) => WidenLower(source);
        [Intrinsic] public static Vector128<double> WidenLower(Vector128<float> source) => WidenLower(source);
        [Intrinsic] public static Vector128<ushort> WidenUpper(Vector128<byte> source) => WidenUpper(source);
        [Intrinsic] public static Vector128<short> WidenUpper(Vector128<sbyte> source) => WidenUpper(source);
        [Intrinsic] public static Vector128<int> WidenUpper(Vector128<short> source) => WidenUpper(source);
        [Intrinsic] public static Vector128<uint> WidenUpper(Vector128<ushort> source) => WidenUpper(source);
        [Intrinsic] public static Vector128<long> WidenUpper(Vector128<int> source) => WidenUpper(source);
        [Intrinsic] public static Vector128<ulong> WidenUpper(Vector128<uint> source) => WidenUpper(source);
        [Intrinsic] public static Vector128<double> WidenUpper(Vector128<float> source) => WidenUpper(source);
        public static (Vector128<ushort> Lower, Vector128<ushort> Upper) Widen(Vector128<byte> source) => (WidenLower(source), WidenUpper(source));
        public static (Vector128<short> Lower, Vector128<short> Upper) Widen(Vector128<sbyte> source) => (WidenLower(source), WidenUpper(source));
        public static (Vector128<int> Lower, Vector128<int> Upper) Widen(Vector128<short> source) => (WidenLower(source), WidenUpper(source));
        public static (Vector128<uint> Lower, Vector128<uint> Upper) Widen(Vector128<ushort> source) => (WidenLower(source), WidenUpper(source));
        public static (Vector128<long> Lower, Vector128<long> Upper) Widen(Vector128<int> source) => (WidenLower(source), WidenUpper(source));
        public static (Vector128<ulong> Lower, Vector128<ulong> Upper) Widen(Vector128<uint> source) => (WidenLower(source), WidenUpper(source));
        public static (Vector128<double> Lower, Vector128<double> Upper) Widen(Vector128<float> source) => (WidenLower(source), WidenUpper(source));
        [Intrinsic] public static Vector128<byte> Narrow(Vector128<ushort> lower, Vector128<ushort> upper) => Narrow(lower, upper);
        [Intrinsic] public static Vector128<sbyte> Narrow(Vector128<short> lower, Vector128<short> upper) => Narrow(lower, upper);
        [Intrinsic] public static Vector128<short> Narrow(Vector128<int> lower, Vector128<int> upper) => Narrow(lower, upper);
        [Intrinsic] public static Vector128<ushort> Narrow(Vector128<uint> lower, Vector128<uint> upper) => Narrow(lower, upper);
        [Intrinsic] public static Vector128<int> Narrow(Vector128<long> lower, Vector128<long> upper) => Narrow(lower, upper);
        [Intrinsic] public static Vector128<uint> Narrow(Vector128<ulong> lower, Vector128<ulong> upper) => Narrow(lower, upper);
        [Intrinsic] public static Vector128<float> Narrow(Vector128<double> lower, Vector128<double> upper) => Narrow(lower, upper);

        // Lanes of another type.
        [Intrinsic] public static Vector128<double> ConvertToDouble(Vector128<long> vector) => ConvertToDouble(vector);
        [Intrinsic] public static Vector128<double> ConvertToDouble(Vector128<ulong> vector) => ConvertToDouble(vector);
        [Intrinsic] public static Vector128<float> ConvertToSingle(Vector128<int> vector) => ConvertToSingle(vector);
        [Intrinsic] public static Vector128<float> ConvertToSingle(Vector128<uint> vector) => ConvertToSingle(vector);
        [Intrinsic] public static Vector128<int> ConvertToInt32(Vector128<float> vector) => ConvertToInt32(vector);
        [Intrinsic] public static Vector128<uint> ConvertToUInt32(Vector128<float> vector) => ConvertToUInt32(vector);
        [Intrinsic] public static Vector128<long> ConvertToInt64(Vector128<double> vector) => ConvertToInt64(vector);
        [Intrinsic] public static Vector128<ulong> ConvertToUInt64(Vector128<double> vector) => ConvertToUInt64(vector);
        [Intrinsic] public static Vector128<int> ConvertToInt32Native(Vector128<float> vector) => ConvertToInt32Native(vector);
        [Intrinsic] public static Vector128<uint> ConvertToUInt32Native(Vector128<float> vector) => ConvertToUInt32Native(vector);
        [Intrinsic] public static Vector128<long> ConvertToInt64Native(Vector128<double> vector) => ConvertToInt64Native(vector);
        [Intrinsic] public static Vector128<ulong> ConvertToUInt64Native(Vector128<double> vector) => ConvertToUInt64Native(vector);
    }
}
