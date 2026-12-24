// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReplaceableConstructionReader
{
    // What the instruction constructs where it is a newobj of a class whose objects locals can replace, or null.
    ReplaceableConstruction? Read(CilInstruction instruction);
}

// A newobj of a class whose constructor only sets the object's fields.
internal sealed record ReplaceableConstruction(CliTypeIdentity Type, MethodInstanceModel Constructor,
    ImmutableArray<ConstructorFieldStore> Stores);
