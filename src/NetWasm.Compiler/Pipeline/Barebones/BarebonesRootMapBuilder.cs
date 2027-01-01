// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Gives every method of a barebones program an empty root map, so none publishes a root for a collector there is not.
internal sealed class BarebonesRootMapBuilder : ICompilationRootMapBuilder
{
    public ReachableProgram Analyze(
        MetadataCompilationSnapshot metadata,
        CompilationLayouts layouts,
        ReachableProgram program,
        IdleTargetPolicy idleTargets,
        CompiledUnitState? units = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        return program with
        {
            RootMaps = program.Methods.ToImmutableDictionary(
                static pair => pair.Key, static pair => Empty(pair.Value)),
            ConstructedRootMaps = program.ConstructedMethods.ToImmutableDictionary(
                static pair => pair.Key, static pair => Empty(pair.Value), StringComparer.Ordinal),
        };
    }

    private static MethodRootMap Empty(ManagedMethodBody method) => new(
        method.Method.Definition.Key,
        ImmutableDictionary<RootSource, int>.Empty,
        ImmutableDictionary<int, SafepointRootMap>.Empty);
}
