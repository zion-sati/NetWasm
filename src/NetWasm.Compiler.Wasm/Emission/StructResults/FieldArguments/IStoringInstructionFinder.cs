// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

internal interface IStoringInstructionFinder
{
    // The offset of the store that takes the whole load at the index, past nops, to storage of the argument's type that its fields can be
    // written to; or null.
    int? Find(FieldArgumentScan scan, ImmutableArray<CilInstruction> instructions, int index, CliTypeIdentity type);
}
