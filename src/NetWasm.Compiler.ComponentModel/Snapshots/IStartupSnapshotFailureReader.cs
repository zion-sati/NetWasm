// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Snapshots;

public interface IStartupSnapshotFailureReader
{
    /// <summary>Why the evaluator stopped before setup's end, from what it printed.</summary>
    StartupSnapshotFailure Read(ToolResult result);
}
