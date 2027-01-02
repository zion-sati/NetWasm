// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The program could make no Type object of a type it compares one with, so the comparison fails for good and the code behind it may
// be gone (TypeSwitchFolder). An object of an added type gives its own, and from it a program gets those of the types that its base
// type, its interfaces, its arguments and its declaring type name.
internal sealed class FoldedTypeObstacleFinder(IRuntimeTypeFactsClosurePlannerFactory planners, IProgramItemHasher hasher) : IAddedTypeObstacleFinder
{
    private static readonly RuntimeTypeFactReads s_every = new(GenericArguments: true, DeclaringTypes: true, GenericDefinitions: true,
        ElementTypes: true, Interfaces: true, NullableUnderlyingTypes: true);

    private readonly IRuntimeTypeFactsClosurePlannerFactory _planners = planners ?? throw new ArgumentNullException(nameof(planners));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public string? Find(CliTypeIdentity type, KeptCompilation kept, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        return _planners.Create(request.Metadata, metadata.TypeDefinitions).Plan([type], s_every).Prepend(type)
            .FirstOrDefault(given => request.Inputs.Previous.Items.Contains(_hasher.Hash(ProgramItemKinds.FoldedTypes, given.CanonicalName))) is { } folded
            ? $"{type} is new and gives the program a Type of {folded}, whose comparisons were left out"
            : null;
    }
}
