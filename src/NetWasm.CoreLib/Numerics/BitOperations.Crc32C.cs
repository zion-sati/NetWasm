// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Numerics/BitOperations.cs
// NetWasm deviation: Crc32C is apart, because its table is an array made at run time, and NetWasm.Barebones shares BitOperations.cs.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace System.Numerics
{
    public static partial class BitOperations
    {
        /// <summary>
        /// Accumulates the CRC (Cyclic redundancy check) checksum.
        /// </summary>
        /// <param name="crc">The base value to calculate checksum on</param>
        /// <param name="data">The data for which to compute the checksum</param>
        /// <returns>The CRC-checksum</returns>
        [Intrinsic]
        [CLSCompliant(false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Crc32C(uint crc, byte data)
        {
            if (Sse42.IsSupported)
            {
                return Sse42.Crc32(crc, data);
            }

            if (Crc32.IsSupported)
            {
                return Crc32.ComputeCrc32C(crc, data);
            }

            return Crc32Fallback.Crc32C(crc, data);
        }

        /// <summary>
        /// Accumulates the CRC (Cyclic redundancy check) checksum.
        /// </summary>
        /// <param name="crc">The base value to calculate checksum on</param>
        /// <param name="data">The data for which to compute the checksum</param>
        /// <returns>The CRC-checksum</returns>
        [Intrinsic]
        [CLSCompliant(false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Crc32C(uint crc, ushort data)
        {
            if (Sse42.IsSupported)
            {
                return Sse42.Crc32(crc, data);
            }

            if (Crc32.IsSupported)
            {
                return Crc32.ComputeCrc32C(crc, data);
            }

            return Crc32Fallback.Crc32C(crc, data);
        }

        /// <summary>
        /// Accumulates the CRC (Cyclic redundancy check) checksum.
        /// </summary>
        /// <param name="crc">The base value to calculate checksum on</param>
        /// <param name="data">The data for which to compute the checksum</param>
        /// <returns>The CRC-checksum</returns>
        [Intrinsic]
        [CLSCompliant(false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Crc32C(uint crc, uint data)
        {
            if (Sse42.IsSupported)
            {
                return Sse42.Crc32(crc, data);
            }

            if (Crc32.IsSupported)
            {
                return Crc32.ComputeCrc32C(crc, data);
            }

            return Crc32Fallback.Crc32C(crc, data);
        }

        /// <summary>
        /// Accumulates the CRC (Cyclic redundancy check) checksum.
        /// </summary>
        /// <param name="crc">The base value to calculate checksum on</param>
        /// <param name="data">The data for which to compute the checksum</param>
        /// <returns>The CRC-checksum</returns>
        [Intrinsic]
        [CLSCompliant(false)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Crc32C(uint crc, ulong data)
        {
            if (Sse42.X64.IsSupported)
            {
                // This intrinsic returns a 64-bit register with the upper 32-bits set to 0.
                return (uint)Sse42.X64.Crc32(crc, data);
            }

            if (Crc32.Arm64.IsSupported)
            {
                return Crc32.Arm64.ComputeCrc32C(crc, data);
            }

            return Crc32C(Crc32C(crc, (uint)(data)), (uint)(data >> 32));
        }

        private static class Crc32Fallback
        {
            // CRC-32 transition table.
            // While this implementation is based on the Castagnoli CRC-32 polynomial (CRC-32C),
            // x32 + x28 + x27 + x26 + x25 + x23 + x22 + x20 + x19 + x18 + x14 + x13 + x11 + x10 + x9 + x8 + x6 + x0,
            // this version uses reflected bit ordering, so 0x1EDC6F41 becomes 0x82F63B78u.
            // This is computed lazily so as to avoid increasing the assembly size for data that's
            // only needed on a fallback path.
            private static readonly uint[] s_crcTable = Crc32ReflectedTable.Generate(0x82F63B78u);

            internal static uint Crc32C(uint crc, byte data)
            {
                ref uint lookupTable = ref MemoryMarshal.GetArrayDataReference(s_crcTable);
                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ data)) ^ (crc >> 8);

                return crc;
            }

            internal static uint Crc32C(uint crc, ushort data)
            {
                ref uint lookupTable = ref MemoryMarshal.GetArrayDataReference(s_crcTable);

                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ (byte)data)) ^ (crc >> 8);
                data >>= 8;
                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ data)) ^ (crc >> 8);

                return crc;
            }

            internal static uint Crc32C(uint crc, uint data)
            {
                ref uint lookupTable = ref MemoryMarshal.GetArrayDataReference(s_crcTable);
                return Crc32CCore(ref lookupTable, crc, data);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static uint Crc32CCore(ref uint lookupTable, uint crc, uint data)
            {
                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ (byte)data)) ^ (crc >> 8);
                data >>= 8;
                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ (byte)data)) ^ (crc >> 8);
                data >>= 8;
                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ (byte)data)) ^ (crc >> 8);
                data >>= 8;
                crc = Unsafe.Add(ref lookupTable, (nint)(byte)(crc ^ data)) ^ (crc >> 8);

                return crc;
            }
        }
    }
}
