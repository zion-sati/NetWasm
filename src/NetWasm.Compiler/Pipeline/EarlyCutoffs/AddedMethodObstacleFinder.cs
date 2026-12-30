// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A module's initializers run as it starts, and an export is a host's to call. An override is ChangedOverrideReader's. One that is
// looked up by its name is LookedUpMemberObstacleFinder's.
internal sealed class AddedMethodObstacleFinder(IAddedDefinitionReader definitions) : IAddedDefinitionObstacleFinder
{
    private readonly IAddedDefinitionReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // A static constructor that the compiler wrote may run as late as the first use of a field it gives a value, and only new code
        // uses those (StaticConstructorObstacleFinder). One of the user's is part of its type's shape. New code checks that a
        // constructor ran, those of new types too (MissingInitializerFinder). A type that an edit took away and this one brings back is
        // not new: the program may have run it.
        var types = _definitions.Read(request.Inputs.Changes, HandleKind.TypeDefinition).ToHashSet();
        return _definitions.Read(request.Inputs.Changes, HandleKind.MethodDefinition).Select(metadata.Methods.GetMethod)
            .FirstOrDefault(method => method.IsCalledByHost || IsOfModule(method, metadata) && !types.Contains(method.DeclaringType)) is { } entered
                ? $"{metadata.Symbols.Format(entered)} is new, and more than the calls that name it run it"
                : null;
    }

    private static bool IsOfModule(MethodDefinitionModel method, ProgramMetadataServices metadata) =>
        method.Name == ".cctor" && metadata.Types.GetTypeDefinition(method.DeclaringType) is { Namespace: "", Name: "<Module>" };
}
