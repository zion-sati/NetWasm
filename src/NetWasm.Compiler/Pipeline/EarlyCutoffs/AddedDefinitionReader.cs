// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AddedDefinitionReader : IAddedDefinitionReader
{
    public ImmutableArray<EntityKey> Read(CompilationInputChanges changes, HandleKind kind)
    {
        ArgumentNullException.ThrowIfNull(changes);
        return [.. changes.Assemblies.SelectMany(assembly => assembly.Added.Where(token => MetadataTokens.EntityHandle(token).Kind == kind)
            .Select(token => new EntityKey(new AssemblyIdentity(assembly.Name), token)))];
    }
}
