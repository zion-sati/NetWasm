// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A struct that the program keeps only in fields and locals until an edit boxes one, or a class it only names. It has its number, its
// layout and its place in the type table.
internal sealed class FirstMadeTypeReader(INullableTypeResolver nullables, IProgramItemHasher hasher) : IFirstMadeTypeReader
{
    private readonly INullableTypeResolver _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public ImmutableArray<CliTypeIdentity> Read(IEnumerable<ReachableMethodAnalysis> methods, UnitPlans plans, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var facts = methods.Select(static method => method.Instructions).ToArray();
        return [.. facts.SelectMany(static method => method.AllocatedTypes)
            // The elements of an array are boxed by code that is there, and so is a struct that a call of an interface method names.
            .Concat(facts.SelectMany(static method => method.RuntimeTypes).Where(type => IsBoxable(type, metadata) && IsNew(type, request.Inputs.Previous)))
            .Where(type => plans.Numbers.Types.ContainsKey(type.CanonicalName))
            .Except(plans.Program.AllocatedTypes)
            .OrderBy(static type => type.CanonicalName, StringComparer.Ordinal)];
    }

    // Code that boxes those that the program named before has been compiled with it.
    private bool IsNew(CliTypeIdentity type, CompilationInputs previous) => !previous.Items.Contains(_hasher.Hash(ProgramItemKinds.RuntimeTypes, type.CanonicalName));

    // A box of a nullable is one of the value in it.
    private bool IsBoxable(CliTypeIdentity type, ProgramMetadataServices metadata) => type is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
        !type.ContainsGenericParameters && _nullables.Resolve(type) is null && !metadata.TypeDefinitions.ResolveTypeIdentity(type).IsByRefLike;
}
