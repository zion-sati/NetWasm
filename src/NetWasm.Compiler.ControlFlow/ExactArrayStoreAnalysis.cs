// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>Finds the element stores that cannot throw ArrayTypeMismatchException.</summary>
public interface IExactArrayStoreAnalysis
{
    /// <summary>
    /// The offsets of the stelem and stelem.ref instructions whose array's static element type is its actual one on
    /// every path to them. The entry stacks give each reachable instruction's stack; an argument's type is asked for by
    /// its index, counting <c>this</c>.
    /// </summary>
    ImmutableHashSet<int> ExactStores(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType);
}

// A reference store needs the covariant check only because an array can be typed by a base of its element type.
// Verified IL makes the value assignable to the static element type, so when that type is the array's actual element
// type the check cannot fail: the array came from newarr, or its static element type is a sealed class or string.
// RyuJIT skips the same check.
// Emission plans its checks with this analysis and exception discovery asks it which stores need no exception, so a
// program whose every reference store is exact carries no ArrayTypeMismatchException.
public sealed class ExactArrayStoreAnalysis(IExactArrayStateSolver states) : IExactArrayStoreAnalysis
{
    private readonly IExactArrayStateSolver _states = states ?? throw new ArgumentNullException(nameof(states));

    public ImmutableHashSet<int> ExactStores(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks,
        ImmutableArray<CliTypeIdentity> localSignatureTypes,
        Func<int, CliTypeIdentity> argumentType)
    {
        ArgumentNullException.ThrowIfNull(instructionEntryStacks);
        ArgumentNullException.ThrowIfNull(argumentType);
        if (!instructions.Any(static instruction =>
                instruction.Operation is CilOperation.StoreArrayElementReference or CilOperation.StoreArrayElement))
        {
            return [];
        }

        var states = _states.Solve(instructions, instructionEntryStacks, localSignatureTypes, argumentType);
        var stores = ImmutableHashSet.CreateBuilder<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation is CilOperation.StoreArrayElementReference or CilOperation.StoreArrayElement &&
                states[index] is { Length: >= 3 } state && state[^3])
            {
                stores.Add(instructions[index].Offset);
            }
        }
        return stores.ToImmutable();
    }
}
