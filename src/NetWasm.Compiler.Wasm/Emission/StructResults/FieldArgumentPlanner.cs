// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults.FieldArguments;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// The struct arguments passed by their fields, each read in place when every use of it allows (the scan of
// FieldArguments), else copied into the frame at the entry.
internal sealed class FieldArgumentPlanner(IFieldArgumentLayoutReader layouts, IFieldArgumentUseScanner scanner) : IFieldArgumentPlanner
{
    private readonly IFieldArgumentLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IFieldArgumentUseScanner _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));

    public FieldArgumentPlan Plan(StructuredMethod method, MethodDefinitionModel definition, MethodSignatureModel signature,
        StructResultShape? returnShape, IReadOnlySet<int> laneLocals, IReadOnlySet<int> ownedStores)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(laneLocals);
        ArgumentNullException.ThrowIfNull(ownedStores);
        var layout = _layouts.Read(definition, signature);
        var scan = new FieldArgumentScan(method, returnShape, laneLocals, ownedStores, HasFilters(method));
        var copied = layout.Arguments.ToBuilder();
        var inPlace = new Dictionary<int, FieldArgument>();
        var addresses = ImmutableHashSet.CreateBuilder<int>();
        var loads = ImmutableDictionary.CreateBuilder<int, (int, CliValueKind)>();
        var forwarded = ImmutableDictionary.CreateBuilder<(int, int), int>();
        var returned = ImmutableDictionary.CreateBuilder<int, int>();
        var stored = ImmutableDictionary.CreateBuilder<int, int>();
        var forwardedLoads = ImmutableHashSet.CreateBuilder<int>();
        var confined = new HashSet<int>();
        foreach (var (argument, fieldArgument) in layout.Arguments)
        {
            if (_scanner.Scan(scan, argument, fieldArgument) is not { } scanned)
            {
                continue;
            }
            if (scanned.Confined)
            {
                confined.Add(argument);
            }
            foreach (var use in scanned.Uses.Forwards)
            {
                forwarded[(use.Call.Call, use.Call.Position)] = argument;
                forwardedLoads.Add(use.Load);
            }
            foreach (var use in scanned.Uses.Returns)
            {
                returned[use.Return] = argument;
                forwardedLoads.Add(use.Load);
            }
            foreach (var use in scanned.Uses.Stores)
            {
                stored[use.Store] = argument;
                forwardedLoads.Add(use.Load);
            }
            foreach (var use in scanned.Uses.Reads)
            {
                addresses.Add(use.Load);
                foreach (var load in use.Loads)
                {
                    loads[load.Offset] = (load.Parameter, load.Kind);
                }
            }
            // Read in place: no frame copy, so not a field argument for the frame.
            copied.Remove(argument);
            inPlace.Add(argument, fieldArgument);
        }
        return new(layout.ArgumentParameters, copied.ToImmutable(), inPlace.ToImmutableDictionary(), addresses.ToImmutable(),
            loads.ToImmutable(), forwarded.ToImmutable(), forwardedLoads.ToImmutable(), returned.ToImmutable(), [.. confined])
        {
            Stored = stored.ToImmutable(),
        };
    }

    private static bool HasFilters(StructuredMethod method) =>
        method.ExceptionGroups.Values.Any(group => group.Clauses.Any(clause => clause.FilterOffset is not null));
}
