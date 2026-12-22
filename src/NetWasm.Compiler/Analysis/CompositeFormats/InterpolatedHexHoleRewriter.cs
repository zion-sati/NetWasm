// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

// An interpolated hole with an item format, such as {b:X2}, calls the handler's AppendFormatted<T>(value, format),
// which passes the format to the value's TryFormat: a program that reaches one carries Number's parser of every item
// format of the type, with the format read at run time. Where the value is a primitive integer, the format a
// constant hexadecimal one and the handler a DefaultInterpolatedStringHandler or a StringBuilder's handler built
// without a custom formatter, the call becomes InterpolatedHexHoles' method for that handler, which writes the same
// digits through the handler's span overloads without the parser (HexadecimalDigits, as HexHole writes them).
//
// The handler's local must hold only handlers built without a custom formatter (IPlainHandlerLocalFinder). One forward
// analysis of the body serves every call in it, so the rule is linear in the body.
internal sealed class InterpolatedHexHoleRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackSlotOriginAnalyzer origins,
    IIntegerHoleReader holes,
    IPlainHandlerLocalFinder plainLocals,
    IHexHoleHelperResolver helpers) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ??
        throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ??
        throw new ArgumentNullException(nameof(stacks));
    private readonly IStackSlotOriginAnalyzer _origins = origins ??
        throw new ArgumentNullException(nameof(origins));
    private readonly IIntegerHoleReader _holes = holes ??
        throw new ArgumentNullException(nameof(holes));
    private readonly IPlainHandlerLocalFinder _plainLocals = plainLocals ??
        throw new ArgumentNullException(nameof(plainLocals));
    private readonly IHexHoleHelperResolver _helpers = helpers ??
        throw new ArgumentNullException(nameof(helpers));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(instruction => _holes.Read(instruction) is not null))
        {
            return body;
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        var producers = _origins.Analyze(validated);
        IReadOnlyDictionary<int, bool>? locals = null;
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (_holes.Read(instruction) is not { } hole ||
                !validated.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack) ||
                stack.Length < hole.Parameters + 1 ||
                producers.Producer(instruction.Offset, stack.Length - 1) is not { } formatProducer ||
                body.Instructions[formatProducer] is not
                {
                    Operation: CilOperation.LoadString,
                    Operand: CilOperand.UserString { Value: var format },
                } ||
                !CompositeFormatParser.IsHexadecimal(format) ||
                producers.Producer(instruction.Offset, stack.Length - hole.Parameters - 1) is not { } receiver ||
                body.Instructions[receiver] is not
                {
                    Operation: CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } ||
                !(locals ??= _plainLocals.Find(new(body, validated.InstructionEntryStacks, producers)))[local])
            {
                continue;
            }
            rewritten ??= body.Instructions.ToBuilder();
            rewritten[index] = instruction with
            {
                Operation = CilOperation.Call,
                Operand = new CilOperand.MethodInstance(_helpers.Resolve(hole)),
            };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable() };
    }
}
