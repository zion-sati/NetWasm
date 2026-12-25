// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IStaticImageReader
{
    /// <summary>The first size bytes of the module's memory as an engine leaves them after the module's data is in it.</summary>
    byte[] Read(byte[] application, int size);
}
