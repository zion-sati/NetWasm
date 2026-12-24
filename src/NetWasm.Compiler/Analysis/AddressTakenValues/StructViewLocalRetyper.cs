// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

internal interface IStructViewLocalRetyper
{
    CilMethodBody Retype(CilMethodBody body);
}

// Retypes the struct locals a body uses only as another struct of their size (StructViewLocalFinder), as inlined
// Matrix4x4 and Matrix3x2 operators leave their temporaries, so that the struct replacer, which keeps a local of one
// type that a view reads as another whole, splits them. A body with no Unsafe.As view of an address it takes is left as
// it is without building its stacks.
internal sealed class StructViewLocalRetyper(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    IRuntimeIntrinsicRegistry intrinsics,
    IStructViewLocalFinder finder,
    bool enabled) : IStructViewLocalRetyper
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IStructViewLocalFinder _finder = finder ?? throw new ArgumentNullException(nameof(finder));

    public CilMethodBody Retype(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !HasView(body)) return body;
        var validated = _stacks.Validate(_graphs.Build(body));
        var retype = _finder.Find(body, validated, _origins.Analyze(validated));
        if (retype.Locals.IsEmpty) return body;
        var instructions = body.Instructions.ToBuilder();
        foreach (var (index, instruction) in retype.Edits) instructions[index] = instruction;
        var types = body.LocalSignatureTypes.ToBuilder();
        foreach (var (local, type) in retype.Locals) types[local] = type;
        return body with { Instructions = instructions.ToImmutable(), LocalSignatureTypes = types.ToImmutable() };
    }

    private bool HasView(CilMethodBody body) =>
        body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadLocalAddress) &&
        body.Instructions.Any(instruction =>
            instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
            _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic == RuntimeIntrinsic.UnsafeAs);
}
