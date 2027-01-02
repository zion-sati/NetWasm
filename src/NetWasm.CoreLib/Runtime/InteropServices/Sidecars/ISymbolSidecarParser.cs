// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Sidecars
{
    internal interface ISymbolSidecarParser
    {
        // The file as a sidecar of that kind from that build; throws FormatException naming what is wrong. The bytes are
        // the sidecar's from then on, which may change them.
        SymbolSidecar Parse(byte[] bytes, ushort kind, string buildId);
    }
}
