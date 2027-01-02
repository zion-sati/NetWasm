// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>What a served compile leaves to do once its answer is given: the files nwc keeps for the next edit, in their order.</summary>
internal sealed class WorkAfterAnswer
{
    public Queue<Action> Steps { get; } = new();
}
