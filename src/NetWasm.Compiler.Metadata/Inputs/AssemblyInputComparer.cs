// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.Inputs;

public sealed class AssemblyInputComparer : IAssemblyInputComparer
{
    public AssemblyInputDelta Compare(AssemblyInputs? previous, AssemblyInputs current)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (previous is not null && previous.Content == current.Content) return new(current.Name, AssemblyInputChange.Unchanged, []);
        if (previous?.Detail is not { } old || current.Detail is not { } now) return new(current.Name, AssemblyInputChange.Unknown, []);
        var shapeChanged = new AssemblyInputDelta(current.Name, AssemblyInputChange.ShapeChanged, []);
        if (old.Shape != now.Shape || old.Bodies.Count != now.Bodies.Count) return shapeChanged;
        var changed = ImmutableArray.CreateBuilder<int>();
        foreach (var (token, body) in now.Bodies)
        {
            if (!old.Bodies.TryGetValue(token, out var oldBody)) return shapeChanged;
            if (oldBody != body) changed.Add(token);
        }
        changed.Sort();
        return new(current.Name, AssemblyInputChange.BodiesChanged, changed.ToImmutable());
    }
}
