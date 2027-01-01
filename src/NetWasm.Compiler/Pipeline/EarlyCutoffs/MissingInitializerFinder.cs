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
// own, and so does one of which the program used no static field or made no object.
internal sealed class MissingInitializerFinder(IAddedTypeReader types, IFirstMadeTypeReader made) : IMissingInitializerFinder
{
    private readonly IAddedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFirstMadeTypeReader _made = made ?? throw new ArgumentNullException(nameof(made));

    public ImmutableArray<WrittenMethod> Find(EditedMethods methods, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        // Only an edit of a hot-reload build may add a type.
        if (kept.Facts.PatchLedger is not { } ledger) return [];
        var added = ledger.Initializers.Select(static initializer => initializer.Constructor).ToHashSet();
        return [.. _types.Read(methods.Methods, kept.Plans.Numbers, request, metadata).Concat(_made.Read(methods.Methods, kept.Plans, request, metadata))
            .Concat(StaticFieldOwners(methods, metadata)).Distinct()
            .Select(type => Constructor(type, metadata)).OfType<WrittenMethod>()
            .Where(constructor => !kept.Plans.Program.Has(constructor.Definition, constructor.Constructed) && !added.Contains(constructor.Key))];
    }

    // An open generic type has none that runs, and neither has an array or a pointer.
    private static WrittenMethod? Constructor(CliTypeIdentity type, ProgramMetadataServices metadata)
    {
        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation)) return null;
        var definition = metadata.TypeDefinitions.ResolveTypeIdentity(type);
        if (definition.FindStaticConstructor(metadata.Methods) is not { } constructor) return null;
        if (type.Shape == CliTypeShape.Named) return definition.GenericArity == 0 ? new(constructor) : null;
        var method = metadata.Methods.GetMethod(constructor);
        return new(constructor, new(method, type, [], method.Signature.Substitute(type.TypeArguments, [])));
    }

    private static IEnumerable<CliTypeIdentity> StaticFieldOwners(EditedMethods methods, ProgramMetadataServices metadata) =>
        methods.Methods.SelectMany(static method => method.Instructions.Entities)
            .Where(static entity => entity.Operation is CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
            .Select(entity => CliTypeIdentity.FromDefinition(metadata.Types.GetTypeDefinition(metadata.Fields.GetField(entity.Entity).DeclaringType)))
            .Concat(methods.Methods.SelectMany(static method => method.Instructions.Fields).Where(static field => field.Definition.IsStatic).Select(static field => field.DeclaringType));
}
