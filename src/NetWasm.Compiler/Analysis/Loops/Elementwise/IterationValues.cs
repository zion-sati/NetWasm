// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

// A vector loop computes a value where it is read and leaves the local that held it unwritten. That is the same program when
// the local passes nothing on: not to a later iteration, not to the code behind the loop, and not through its address. All
// loops of a method share one liveness analysis, made when the first of them asks. The analysis takes no protected regions,
// so in a method that has any no local qualifies.
internal sealed class IterationValues : IIterationValues
{
    private readonly CilMethodBody _method;
    private readonly Lazy<CilSlotLiveness> _liveness;
    private readonly Lazy<HashSet<int>> _addressed;

    public IterationValues(ICilSlotLivenessAnalyzer liveness, CilMethodBody method, IReadOnlyDictionary<int, int> indices)
    {
        ArgumentNullException.ThrowIfNull(liveness);
        ArgumentNullException.ThrowIfNull(indices);
        _method = method ?? throw new ArgumentNullException(nameof(method));
        _liveness = new(() => liveness.Analyze(method.Instructions, indices, Enumerable.Range(0, method.Locals.Length).Select(static local => (false, local))));
        _addressed = new(() => [.. method.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadLocalAddress)
            .Select(static instruction => ((CilOperand.Index)instruction.Operand).Value)]);
    }

    public bool Hold(IReadOnlyDictionary<int, ElementwiseNode> values, params int[] resumptions)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(resumptions);
        return values.Count == 0 || _method.ExceptionRegions.IsEmpty && values.All(held => Fits(held.Key, held.Value) &&
            !_addressed.Value.Contains(held.Key) && !resumptions.Any(index => _liveness.Value.IsLive((false, held.Key), index)));
    }

    // A narrower local keeps only some of the value's bits.
    private bool Fits(int local, ElementwiseNode value) => Lane(_method.LocalSignatureTypes[local]) is not CliValueKind.Unknown and var kind &&
        Kind(value) is var held && (held == kind || held == CliValueKind.Unknown);
}
