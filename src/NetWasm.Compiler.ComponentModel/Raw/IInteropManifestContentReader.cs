// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Raw;

public interface IInteropManifestContentReader
{
    /// <summary>Reads what a JavaScript host is written from: the interop manifest without what only TypeScript types say.</summary>
    byte[] Read(string manifestPath);
}
