// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// The program's code still runs it at the first access to one of its type's fields.
internal sealed class LostStaticConstructorObstacleFinder : IAddedDefinitionObstacleFinder
{
    public string? Find(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var lost = request.Inputs.Previous.Contributions.Where(static method => method.Key.Contains("::.cctor", StringComparison.Ordinal))
            .Where(method => request.Inputs.Current.Find(method.Value.Assembly)?.Detail is { } now && !now.Bodies.ContainsKey(method.Value.Token))
            .Select(static method => method.Key).Min(StringComparer.Ordinal);
        return lost is null ? null : $"{lost} is gone";
    }
}
