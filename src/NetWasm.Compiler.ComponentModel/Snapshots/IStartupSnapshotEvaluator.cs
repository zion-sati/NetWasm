// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Snapshots;

public interface IStartupSnapshotEvaluator
{
    /// <summary>
    /// Runs the runtime setup of a merged core module that asks for a startup snapshot, and rewrites the module to start
    /// with the memory that setup left behind. A module that asks for none stays as it is.
    /// </summary>
    void Evaluate(string modulePath, ComponentTarget target, bool keepNames, bool relaxedSimd);
}
