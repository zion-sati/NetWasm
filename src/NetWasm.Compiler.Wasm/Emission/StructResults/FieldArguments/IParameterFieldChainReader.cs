// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IParameterFieldChainReader
{
    // The field loads the argument address at the index goes to: one ldfld, or, as the scalar replacer's entry copy of a split
    // argument reads it, a chain of `dup; ldfld f; stloc` ending in an ldfld (nops between); or null when a load names no
    // lane of the argument.
    ParameterFieldChain? Read(ImmutableArray<CilInstruction> instructions, int index, FieldArgument fieldArgument);
}
