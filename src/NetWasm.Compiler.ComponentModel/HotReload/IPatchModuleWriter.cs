// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IPatchModuleWriter
{
    /// <summary>A module that gives a running hot-reload build the edit's functions and data as it is instantiated.</summary>
    byte[] Write(PatchModuleRequest request);
}
