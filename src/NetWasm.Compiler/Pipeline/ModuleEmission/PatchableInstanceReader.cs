// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal sealed class PatchableInstanceReader : IPatchableInstanceReader
{
    public ImmutableArray<UnitMethodInstance> Read(ReachableProgram program, IReadOnlySet<string> assemblies)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(assemblies);
        if (assemblies.Count == 0) return [];
        return [.. program.ConstructedMethods.OrderBy(static method => method.Key, StringComparer.Ordinal)
            .Where(method => assemblies.Contains(method.Value.Method.Definition.Key.Assembly.Name))
            .Select(static method => UnitMethodInstanceCodec.Encode(method.Value.Method))];
    }
}
