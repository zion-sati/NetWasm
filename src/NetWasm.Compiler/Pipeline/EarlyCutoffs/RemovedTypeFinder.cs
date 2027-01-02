// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Only the assemblies that an edit writes again can lose a type.
internal sealed class RemovedTypeFinder(IReadOnlySet<string> edited, IReadOnlySet<(string Assembly, string Name)> defined) : IRemovedTypeFinder
{
    private readonly IReadOnlySet<string> _edited = edited ?? throw new ArgumentNullException(nameof(edited));
    private readonly IReadOnlySet<(string Assembly, string Name)> _defined = defined ?? throw new ArgumentNullException(nameof(defined));

    public CliTypeIdentity? Find(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type switch
        {
            { Shape: CliTypeShape.Named } => _edited.Contains(type.Assembly!.Value.Name) && !_defined.Contains((type.Assembly!.Value.Name, type.FullName!)) ? type : null,
            { Shape: CliTypeShape.GenericInstantiation } => type.Components.Prepend(type.ElementType!).Select(Find).FirstOrDefault(static found => found is not null),
            _ => type.Components.Select(Find).FirstOrDefault(static found => found is not null),
        };
    }
}
