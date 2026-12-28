// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAddedDefinitionReader
{
    // The definitions of the kind that the edit added, by their assemblies and tokens.
    ImmutableArray<EntityKey> Read(CompilationInputChanges changes, HandleKind kind);
}
