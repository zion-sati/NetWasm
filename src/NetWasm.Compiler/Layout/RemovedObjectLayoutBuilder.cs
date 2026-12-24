// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// Lays out the objects managed optimization removed, over layouts the program does not have (they take no type id and no
// field offset): a library whose field's type is missing fails the build at every level, not only where the object stays.
internal sealed class RemovedObjectLayoutBuilder(
    ReachableProgram program,
    IManagedObjectLayoutBuilder unusedLayouts) : IRemovedObjectLayoutBuilder
{
    private readonly ReachableProgram _program = program ??
        throw new ArgumentNullException(nameof(program));
    private readonly IManagedObjectLayoutBuilder _unusedLayouts = unusedLayouts ??
        throw new ArgumentNullException(nameof(unusedLayouts));

    public void Build()
    {
        foreach (var type in _program.RemovedObjectTypes
                     .Where(static type => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation or
                         CliTypeShape.SzArray or CliTypeShape.Array)
                     .OrderBy(static type => type.CanonicalName, StringComparer.Ordinal))
        {
            _unusedLayouts.Build(type);
        }
    }
}
