// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ComponentModel.Merging;

/// <summary>
/// Where every input's entities land in the merged module: the imports no input resolves first,
/// by kind, then each input's definitions in input order, with the functions an input hints
/// never to inline after every other function.
/// </summary>
internal sealed record WasmMergeLayout(
    WasmMergeModule[] Modules,
    // The merged function types, and each input's types among them.
    IReadOnlyList<byte[]> Types,
    int[][] TypeMaps,
    // The merged imports of each kind, as (input, import).
    IReadOnlyList<(int Module, int Import)>[] Imports,
    (int Module, int Function)[] FunctionOrder,
    int FunctionCount,
    WasmMergeIndices[] Indices,
    // The inputs' start functions, and the type of the function that calls them when there are several.
    IReadOnlyList<int> Starts,
    int StartType)
{
    // More than one start function: one more function calls each, in input order.
    public bool HasStartFunction => Starts.Count > 1;

    public int DefinedFunctionCount =>
        FunctionCount - Imports[WasmMergeModule.FunctionKind].Count + (HasStartFunction ? 1 : 0);
}
