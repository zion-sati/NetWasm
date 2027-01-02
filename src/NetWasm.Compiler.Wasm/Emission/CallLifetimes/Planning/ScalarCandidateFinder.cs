// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal sealed class ScalarCandidateFinder : IScalarCandidateFinder
{
    public ImmutableHashSet<int> Find(StructuredMethodHeader header, ScalarCallPreservationPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(header);
        // A try that constant branches leave unreachable has no exception group,
        // but its leave and handler instructions remain, and the graph the plan
        // reads is built without exception regions. Such a method keeps exact
        // lifetimes, as one with a reachable region does.
        if (header.Instructions.Any(instruction => instruction.Operation is
                CilOperation.Leave or CilOperation.EndFinally or CilOperation.EndFilter or
                CilOperation.Rethrow))
        {
            return [];
        }
        var candidates = header.LocalSignatureTypes
            .Select((type, index) => (type, index))
            // Preserve the numeric classes with measured cross-call spill
            // regressions. References and addresses retain the exact-root ABI.
            .Where(item => item.type.StackKind is CliValueKind.F4 or CliValueKind.F8 ||
                policy == ScalarCallPreservationPolicy.Conservative && item.type.StackKind == CliValueKind.I8)
            .Select(item => item.index)
            .ToHashSet();
        foreach (var instruction in header.Instructions)
        {
            if (instruction.Operation == CilOperation.LoadLocalAddress)
            {
                candidates.Remove(CilOperandReader.GetIndex(instruction));
            }
        }
        return [.. candidates];
    }
}
