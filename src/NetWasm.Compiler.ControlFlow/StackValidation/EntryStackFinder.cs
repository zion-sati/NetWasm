// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class EntryStackFinder : IEntryStackFinder
{
    public ImmutableArray<BlockEntryStack> Find(ControlFlowGraph graph)
    {
        var entries = ImmutableArray.CreateBuilder<BlockEntryStack>();
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>();
        Add(graph.Entry.Index, []);
        foreach (var region in graph.MethodBody.ExceptionRegions)
        {
            AddRegion(region.HandlerOffset, region.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter
                ? [CliValueKind.ManagedReference]
                : []);
            if (region.FilterOffset is int filter) AddRegion(filter, [CliValueKind.ManagedReference]);
        }
        return entries.DrainToImmutable();

        void AddRegion(int offset, ImmutableArray<CliValueKind> stack)
        {
            var block = graph.GetBlockAtOffset(offset).Index;
            if (!graph.ReachableBlocks.Contains(block)) return;
            if (!stacks.TryGetValue(block, out var existing)) Add(block, stack);
            else if (!existing.AsSpan().SequenceEqual(stack.AsSpan()))
            {
                throw new CompilerException(new CompilerDiagnostic(
                    DiagnosticCode.InvalidCil,
                    $"incompatible exception entry stack at IL_{offset:x4}",
                    graph.MethodBody.Method.Name,
                    offset));
            }
        }

        void Add(int block, ImmutableArray<CliValueKind> stack)
        {
            stacks.Add(block, stack);
            entries.Add(new(block, stack));
        }
    }
}
