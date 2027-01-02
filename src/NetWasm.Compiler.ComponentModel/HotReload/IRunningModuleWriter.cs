// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IRunningModuleWriter
{
    /// <summary>
    /// The running module, whose functions and types keep their indices, with the bodies of the compiled one. What the
    /// compiled one no longer has stays: the program may still run it.
    /// </summary>
    RunningModule Write(RunningModuleRequest request);
}
