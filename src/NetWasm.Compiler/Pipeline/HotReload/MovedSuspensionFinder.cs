// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class MovedSuspensionFinder(ISuspensionChangeClassifier changes, ISourceMethodNamer names) : IProgramObstacleFinder
{
    private readonly ISuspensionChangeClassifier _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly ISourceMethodNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string? Find(RunningProgramEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var (running, program) = (edit.Previous, edit.Program);
        var moved = program.Methods.Values.Concat(program.ConstructedMethods.Values)
            .Where(body => running.Suspensions.TryGetValue(body.Method.CanonicalName, out var before) &&
                !_changes.Keeps(before, program.Suspensions.TryGetValue(body.Method.CanonicalName, out var after) ? after : []))
            .Select(body => _names.Name(body.Method.DeclaringType.CanonicalName, body.Method.Definition.Name))
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();
        return moved is null ? null : $"the edit changes where {moved} waits, and a call of it may be waiting there";
    }
}
