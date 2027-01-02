// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The methods the running program has a function for with an edit's patch: the last full compile's, and those edits added.</summary>
internal sealed record WrittenFunctions(UnitProgramFacts Program, IReadOnlySet<CompiledMethodKey> Added)
{
    public bool Has(MethodInstanceModel method) =>
        Program.Has(method.Definition.Key, method.IsConstructed ? method : null) || Added.Contains(CompiledMethodKey.Of(method));
}
