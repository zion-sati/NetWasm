// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    using Runtime.InteropServices.Cryptography;

    internal static unsafe partial class Interop
    {
        internal static void GetCryptographicallySecureRandomBytes(
            byte* buffer,
            int length) => Runtime.InteropServices.PlatformServices.Random.Fill(
                new Span<byte>(buffer, length));

        // Upstream's non-cryptographic source (SystemNative_GetNonCryptographicallySecureRandomBytes, used by
        // Path.GetRandomFileName): WASI has one random interface, so it reads the same bytes.
        internal static void GetRandomBytes(byte* buffer, int length) =>
            GetCryptographicallySecureRandomBytes(buffer, length);
    }
}
