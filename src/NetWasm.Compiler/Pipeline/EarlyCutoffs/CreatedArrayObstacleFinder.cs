// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Array.CreateInstance makes an array of a value type if any code names the type, or one that has it as an argument: from the Type of
// Has<Point>, a program gets Point's. A full compile makes these array types (CreatedArrayRootContributor), an edit none.
internal sealed class CreatedArrayObstacleFinder(IArrayDemandReader demands, ICreatedArrayContributorFactory arrays) : ICreatedArrayObstacleFinder
{
    private readonly IArrayDemandReader _demands = demands ?? throw new ArgumentNullException(nameof(demands));
    private readonly ICreatedArrayContributorFactory _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public string? Find(EditedMethods analyzed, UnitProgramFacts program, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var named = analyzed.Methods.SelectMany(static method => method.Instructions.RuntimeTypes).Distinct().ToArray();
        if (named.Length == 0) return null;
        var roots = new RuntimeIntrinsicTypeRoots();
        _arrays.Create(metadata.TypeDefinitions).Contribute(new(_demands.Read(request, metadata), [], named, [], []), roots);
        return roots.AllocatedTypes.Except(program.RuntimeTypes).OrderBy(static type => type.CanonicalName, StringComparer.Ordinal).FirstOrDefault() is { } array
            ? $"Array.CreateInstance can make {array}, which the program does not have"
            : null;
    }
}
