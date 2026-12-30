// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// No call names a static constructor: whatever uses the type checks that it ran. So a type that is new to the program brings its
// own, and so does one of which the program used no static field.
internal sealed class MissingInitializerFinder(IAddedTypeReader types) : IMissingInitializerFinder
{
    private readonly IAddedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));

    public ImmutableArray<WrittenMethod> Find(EditedMethods methods, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only an edit of a hot-reload build may add a type.
        if (kept.Facts.PatchLedger is not { } ledger) return [];
        var added = ledger.Initializers.Select(static initializer => initializer.Constructor.Definition).ToHashSet();
        return [.. _types.Read(methods.Methods, kept.Plans.Numbers, request, metadata)
            .Where(static type => type.Shape == CliTypeShape.Named).Select(type => metadata.TypeDefinitions.ResolveTypeIdentity(type).Key)
            .Concat(StaticFieldOwners(methods, metadata)).Distinct().Select(metadata.Types.GetTypeDefinition)
            .Where(static type => type.GenericArity == 0).Select(type => type.FindStaticConstructor(metadata.Methods)).OfType<EntityKey>()
            .Where(constructor => !kept.Plans.Program.DirectMethods.ContainsKey(constructor) && !added.Contains(constructor))
            .Select(static constructor => new WrittenMethod(constructor))];
    }

    private static IEnumerable<EntityKey> StaticFieldOwners(EditedMethods methods, ProgramMetadataServices metadata) =>
        methods.Methods.SelectMany(static method => method.Instructions.Entities)
            .Where(static entity => entity.Operation is CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
            .Select(entity => metadata.Fields.GetField(entity.Entity).DeclaringType);
}
