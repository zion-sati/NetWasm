// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IStructFieldUseReader
{
    // Every use the body makes of the addresses or objects the operation pushes for one of the variables: ldloca for a struct
    // local, ldloc for a local with an object, ldarg for an argument that is either. The variables come with the types of what
    // the addresses lead to, or of the objects.
    ImmutableArray<StructFieldUse> Read(CilMethodBody body, CilOperation address, IReadOnlyDictionary<int, CliTypeIdentity> variables);
}
