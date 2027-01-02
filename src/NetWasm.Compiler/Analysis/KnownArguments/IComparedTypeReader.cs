// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IComparedTypeReader
{
    // U where the instruction at the index begins `x.GetType() == typeof(U)`, or !=, as C# compiles it, for a closed U.
    CliTypeIdentity? Read(ImmutableArray<CilInstruction> instructions, int index);
}
