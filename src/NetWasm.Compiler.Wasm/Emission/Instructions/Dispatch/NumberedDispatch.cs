// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

/// <summary>
/// A choice among cases by a number a local holds, such as an object's type or a member's descriptor. The cases come in any
/// order. Of those with one number the first is taken, as a test of each in turn would reach it first.
/// </summary>
internal sealed class NumberedDispatch(int keyLocal, bool wide, IEnumerable<(ProgramNumber Key, Action Emit)> cases, Action emitFallback)
{
    public int KeyLocal { get; } = keyLocal;
    public bool Wide { get; } = wide;
    public IEnumerable<(ProgramNumber Key, Action Emit)> Cases { get; } = cases;
    public Action EmitFallback { get; } = emitFallback;
}
