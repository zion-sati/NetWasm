// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IStructFieldUseReader
{
    // Every use the body makes of the addresses the operation pushes for one of the variables: ldloca for a struct local,
    // ldarg for an argument that is a struct's address. The variables come with the types the addresses have.
    ImmutableArray<StructFieldUse> Read(CilMethodBody body, CilOperation address, IReadOnlyDictionary<int, CliTypeIdentity> variables);
}
