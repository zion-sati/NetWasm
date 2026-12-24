// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Snapshots;

public interface IWasmInitialMemoryEnlarger
{
    /// <summary>
    /// The core module with its only memory starting that many 64 KiB pages larger, or null when the memory's maximum
    /// does not allow it.
    /// </summary>
    byte[]? Enlarge(byte[] coreModule, uint pages);
}
