// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Array.CreateInstance makes an array of a value type if any code names the type, or one that has it as an argument: from the Type of
// Has<Point>, a program gets Point's (CreatedArrayRootContributor).
internal sealed class CreatedArrayReader(IArrayDemandReader demands, ICreatedArrayContributorFactory arrays) : ICreatedArrayReader
{
    private readonly IArrayDemandReader _demands = demands ?? throw new ArgumentNullException(nameof(demands));
    private readonly ICreatedArrayContributorFactory _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public IEnumerable<CliTypeIdentity> Read(IEnumerable<CliTypeIdentity> named, EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(named);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        CliTypeIdentity[] types = [.. named.Distinct()];
        if (types.Length == 0) return [];
        var roots = new RuntimeIntrinsicTypeRoots();
        _arrays.Create(metadata.TypeDefinitions).Contribute(new(_demands.Read(request, metadata), [], types, [], []), roots);
        return roots.AllocatedTypes.OrderBy(static type => type.CanonicalName, StringComparer.Ordinal);
    }
}
