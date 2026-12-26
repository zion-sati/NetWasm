// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Snapshots;

/// <param name="Reason">What setup did that the evaluator cannot do, in the evaluator's words.</param>
/// <param name="NeedsMemory">Setup asked for more memory than the module starts with.</param>
public sealed record StartupSnapshotFailure(string Reason, bool NeedsMemory);
