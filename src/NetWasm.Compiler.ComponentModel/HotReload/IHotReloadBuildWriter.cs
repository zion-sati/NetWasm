// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IHotReloadBuildWriter
{
    // The module with a custom section that says which build it is.
    byte[] Write(byte[] bytes, HotReloadBuild build);
}
