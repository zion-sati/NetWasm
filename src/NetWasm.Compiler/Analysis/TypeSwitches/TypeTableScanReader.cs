// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeTableScanReader
{
    // The generic definitions a finished program looks instantiations of up in the type table; null where it reaches a scan
    // that can make every registered type's Type object.
    ImmutableArray<CliTypeIdentity>? Read(ReachableProgram program);
}

// A lookup of an instantiation counts by its calls, as the closure counts it (ReachabilityInstructionAnalyzer): a call that
// does not name the definition, or a lookup that no body calls, is a scan. The bodies are read only where the program holds
// the lookup.
internal sealed class TypeTableScanReader(
    ICalledMethodResolver calledMethods,
    IConstructedTypeLookupReader lookups) : ITypeTableScanReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IConstructedTypeLookupReader _lookups = lookups ?? throw new ArgumentNullException(nameof(lookups));

    public ImmutableArray<CliTypeIdentity>? Read(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var looksUp = false;
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            if (!ReachabilityMarkers.ScansTypeTable(method.Method)) continue;
            if (!ReachabilityMarkers.FindsConstructedType(method.Method)) return null;
            looksUp = true;
        }
        if (!looksUp) return [];
        var definitions = new HashSet<CliTypeIdentity>();
        foreach (var method in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            var instructions = method.Body.Instructions;
            for (var index = 0; index < instructions.Length; index++)
            {
                if (_calledMethods.Resolve(instructions[index]) is not { } called || !ReachabilityMarkers.FindsConstructedType(called))
                    continue;
                if (_lookups.Read(method.Body, index) is not { } definition) return null;
                definitions.Add(definition);
            }
        }
        return definitions.Count == 0 ? null : [.. definitions];
    }
}
