// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// An override or an interface's implementation takes calls made elsewhere, a static constructor runs before its type's
// first use, and an export is a host's to call. One that is looked up by its name is LookedUpMemberObstacleFinder's.
internal sealed class AddedMethodObstacleFinder(IAddedDefinitionReader definitions) : IAddedDefinitionObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // The code that uses a new type is new itself, and checks that its static constructor ran (MissingInitializerFinder). The program's
        // calls that its virtual methods answer are written again (ConcernedCodeFinder). A type that an edit took away and this one brings
        // back is not new: the program may have run it.
        var types = _definitions.Read(request.Inputs.Changes, HandleKind.TypeDefinition).ToHashSet();
        return _definitions.Read(request.Inputs.Changes, HandleKind.MethodDefinition).Select(metadata.Methods.GetMethod)
            .FirstOrDefault(method => method.IsCalledByHost || (method.IsVirtual || method.Name == ".cctor") && !types.Contains(method.DeclaringType)) is { } entered
                ? $"{metadata.Symbols.Format(entered)} is new, and more than the calls that name it run it"
                : null;
    }
}
