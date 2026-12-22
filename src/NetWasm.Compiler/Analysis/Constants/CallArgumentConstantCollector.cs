// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class CallArgumentConstantCollector(
    ICalledMethodResolver calls,
    INonNullValueFlow flow,
    IConstantValueFlow constants,
    IStackEffectResolver effects,
    ISpanAddressReadDecider spanAddresses)
    : ICallArgumentConstantCollector
{
    private const string ReadOnlyCharSpan = CharSpanTypes.ReadOnlyCharSpan;
    private const string CharSpan = CharSpanTypes.CharSpan;

    // Beside a stack entry not known, in place of the parameter it forwards: a value that entered its block, on the
    // block's stack as it starts or in a local the block loads before it stores it.
    private const int Entering = -2;

    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly INonNullValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IConstantValueFlow _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly ISpanAddressReadDecider _spanAddresses = spanAddresses ?? throw new ArgumentNullException(nameof(spanAddresses));

    // Across blocks, references that are not null (NonNullValueFlow) and the constants locals hold (ConstantValueFlow:
    // null and int32, as an inlined callee's argument stored before a branch and passed after it) are followed, and only
    // for a body a call of which passes a reference parameter a value not known that entered its block: the body is then
    // read again with what its blocks start with. Most bodies pass none, and are read once.
    public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(nonNull);
        var calls = Collect(method, nonNull, null, ConstantValueFacts.None, out var entering);
        return entering
            ? Collect(method, nonNull, _flow.Solve(method, nonNull.Sites), _constants.Solve(method.ControlFlow.Graph), out _)
            : calls;
    }

    private ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull, NonNullFlow? flow,
        ConstantValueFacts constants, out bool entering)
    {
        entering = false;
        var result = ImmutableArray.CreateBuilder<ConstantCallEvaluation>();
        // A parameter the method stores to or takes the address of may not hold its caller's value when loaded; an
        // address only a span's Length or IsEmpty reads leaves it as it was.
        var firstParameter = method.Method.FirstParameterArgument;
        var instructions = method.Body.Instructions;
        var changed = new HashSet<int>();
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position].Operation is CilOperation.StoreArgument ||
                instructions[position].Operation is CilOperation.LoadArgumentAddress && !_spanAddresses.ReadsOnly(instructions, position))
                changed.Add(((CilOperand.Index)instructions[position].Operand).Value);
        }
        // A local whose address the method takes may change through it, so only the others are followed, and only
        // within a block: what a block stores, it reads back until it stores again.
        var addressed = new HashSet<int>();
        foreach (var instruction in instructions)
        {
            if (instruction is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index local }) addressed.Add(local.Value);
        }
        // A block starts with the references the flow proves on its stack, and a local it loads before it stores it
        // holds one where the flow proves it does as the block starts. A body of one block has nothing entering.
        var graph = method.ControlFlow.Graph;
        var several = graph.Blocks.Length > 1;
        // What each block holds as it goes, cleared as the next starts.
        var stack = new List<ScalarConstant?>();
        var locals = new Dictionary<int, ScalarConstant>();
        var stored = new HashSet<int>();
        // The locals this block stored a value not known in that entered it.
        var holdingEntered = new HashSet<int>();
        // Beside each entry, the declared parameter it holds the unchanged value of, or -1.
        var forwarded = new List<int>();
        foreach (var block in graph.Blocks)
        {
            stack.Clear();
            locals.Clear();
            stored.Clear();
            holdingEntered.Clear();
            forwarded.Clear();
            // The last instruction read that is not modeled, until the next validated entry fixes the height after it,
            // and what it pushes, where that is known.
            CilInstruction? unmodeled = null;
            ScalarConstant? produced = null;
            if (several && method.ControlFlow.InstructionEntryStacks.TryGetValue(block.Instructions[0].Offset, out var start))
            {
                for (var index = 0; index < start.Length; index++)
                {
                    Push(flow is not null && nonNull.Proves(flow.Stack(block.Index)[index]) ? new ScalarConstant.NonNull() : null, Entering);
                }
            }
            for (var position = 0; position < block.Instructions.Length; position++)
            {
                var instruction = block.Instructions[position];
                if (!method.ControlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var entry)) continue;
                if (unmodeled is { } previous)
                {
                    // An unmodeled instruction leaves the entries below what it pops as they were (a field store or
                    // a void call under a dup leaves the object it took a copy of) and pushes values not known. One
                    // whose stack effect is not known pops from the top and pushes at most one value (dup is
                    // modeled), so the entries below the next height less one keep their facts.
                    var kept = _effects.Resolve(previous) is { } known && known.Pops <= stack.Count &&
                        stack.Count - known.Pops + known.Pushes == entry.Length
                            ? stack.Count - known.Pops
                            : entry.Length == 0 ? 0 : Math.Min(stack.Count, entry.Length - 1);
                    stack.RemoveRange(kept, stack.Count - kept);
                    forwarded.RemoveRange(kept, forwarded.Count - kept);
                    while (stack.Count < entry.Length) Push(null);
                    if (produced is not null && entry.Length != 0) stack[^1] = produced;
                    unmodeled = null;
                    produced = null;
                }
                else if (stack.Count != entry.Length)
                {
                    stack.Clear();
                    forwarded.Clear();
                    for (var index = 0; index < entry.Length; index++) Push(null);
                }
                // Static calls, direct calls to instance methods (constructor chaining and base calls included),
                // callvirt to non-virtual methods (C#'s null-checked instance calls) and newobj. The recorded
                // arguments are the declared parameters, without the receiver.
                // A virtual call is recorded with its dispatch site, whose targets the reducer reads.
                var target = instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                    ? _calls.Resolve(instruction)
                    : null;
                if (target is not null && (instruction.Operation != CilOperation.NewObject || !target.Definition.IsStatic))
                {
                    var count = target.Signature.ParameterTypes.Length;
                    if (count > stack.Count) throw new InvalidOperationException("Validated call stack is shorter than its signature.");
                    var parameters = forwarded.GetRange(forwarded.Count - count, count);
                    var arguments = stack.GetRange(stack.Count - count, count);
                    for (var index = 0; index < count && !entering; index++)
                    {
                        entering = arguments[index] is null && parameters[index] == Entering &&
                            target.Signature.ParameterTypes[index] == CliValueKind.ManagedReference;
                    }
                    result.Add(new(target, [.. arguments])
                    {
                        ForwardedParameters = parameters.Any(static parameter => parameter >= 0)
                            ? [.. parameters.Select(static parameter => Math.Max(parameter, -1))]
                            : default,
                        // A constrained call left in the body has no dispatch site: an empty key marks it unresolved.
                        DispatchSite = instruction.Operation == CilOperation.CallVirtual && target.Definition.IsVirtual
                            ? position >= 1 && block.Instructions[position - 1].Operation == CilOperation.Constrained
                                ? string.Empty
                                : $"{method.Method.CanonicalName}@{instruction.Offset:x8}"
                            : null,
                    });
                }
                if (EmptySpanProduced(block.Instructions, position, target) is { } popped)
                {
                    stack.RemoveRange(stack.Count - popped, popped);
                    forwarded.RemoveRange(forwarded.Count - popped, popped);
                    Push(new ScalarConstant.EmptySpan());
                    continue;
                }
                // A call to methods that return no null (a factory, a caching getter) passes on a reference.
                if (target is not null && instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
                    target.Signature.ReturnType != CliValueKind.Void && nonNull.Returns(method.Method, block.Instructions, position, target))
                {
                    var consumed = target.ArgumentCount;
                    if (consumed > stack.Count) throw new InvalidOperationException("Validated call stack is shorter than its receiver and signature.");
                    stack.RemoveRange(stack.Count - consumed, consumed);
                    forwarded.RemoveRange(forwarded.Count - consumed, consumed);
                    Push(new ScalarConstant.NonNull());
                    continue;
                }
                // A new object or array is never null.
                if (instruction.Operation == CilOperation.NewObject && target is { DeclaringType.IsValueType: false } ||
                    instruction.Operation == CilOperation.NewArray)
                {
                    // The validated stack holds what it consumes (a call's arguments were checked above).
                    var consumed = instruction.Operation == CilOperation.NewArray ? 1 : target!.Signature.ParameterTypes.Length;
                    stack.RemoveRange(stack.Count - consumed, consumed);
                    forwarded.RemoveRange(forwarded.Count - consumed, consumed);
                    Push(new ScalarConstant.NonNull());
                    continue;
                }
                // The stack holds the validated entry's height, so each instruction finds what it pops, and the
                // decoder gives each operation its one operand kind.
                switch (instruction)
                {
                    case { Operation: CilOperation.Nop }:
                        break;
                    case { Operation: CilOperation.LoadNull }:
                        Push(new ScalarConstant.Null());
                        break;
                    case { Operation: CilOperation.LoadString }:
                        Push(new ScalarConstant.NonNull());
                        break;
                    case { Operation: CilOperation.StoreLocal }:
                        var written = ((CilOperand.Index)instruction.Operand).Value;
                        stored.Add(written);
                        if (stack[^1] is { } held && !addressed.Contains(written)) locals[written] = held;
                        else locals.Remove(written);
                        if (stack[^1] is null && forwarded[^1] == Entering) holdingEntered.Add(written);
                        else holdingEntered.Remove(written);
                        stack.RemoveAt(stack.Count - 1);
                        forwarded.RemoveAt(forwarded.Count - 1);
                        break;
                    case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } }
                        when locals.TryGetValue(loaded, out var value):
                        Push(value);
                        break;
                    case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var entered } }
                        when several && !stored.Contains(entered) && constants.TryGetValue(instruction.Offset, out var constant) &&
                            constant.Float is null:
                        Push(constant switch
                        {
                            { IsNull: true } => new ScalarConstant.Null(),
                            { IsNonNull: true } => new ScalarConstant.NonNull(),
                            _ => new ScalarConstant.Int32(constant.Value),
                        });
                        break;
                    case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var entered } }
                        when several && !stored.Contains(entered):
                        Push(flow is not null && nonNull.Proves(flow.Local(block.Index, entered)) ? new ScalarConstant.NonNull() : null, Entering);
                        break;
                    case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var holding } } when holdingEntered.Contains(holding):
                        Push(null, Entering);
                        break;
                    case { Operation: CilOperation.LoadInt32 }:
                        Push(new ScalarConstant.Int32(((CilOperand.ConstantI4)instruction.Operand).Value));
                        break;
                    case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } }
                        when argument >= firstParameter && !changed.Contains(argument):
                        Push(null, argument - firstParameter);
                        break;
                    // The address of a local, argument, static, array element or field is never null (NonNullAddresses).
                    // The instruction pops what it takes (nothing, an object, or an array and its indices) and pushes the
                    // address, which the next validated entry fixes the height for, as for an unmodeled instruction.
                    case { Operation: var operation } when NonNullAddresses.Pushes(operation):
                        unmodeled = instruction;
                        produced = new ScalarConstant.NonNull();
                        break;
                    case { Operation: CilOperation.LoadArgument or CilOperation.LoadLocal }:
                        Push(null);
                        break;
                    case { Operation: CilOperation.Duplicate }:
                        Push(stack[^1], forwarded[^1]);
                        break;
                    case { Operation: CilOperation.Pop }:
                        stack.RemoveAt(stack.Count - 1);
                        forwarded.RemoveAt(forwarded.Count - 1);
                        break;
                    // If-conversion leaves a conditional whose condition inlining made constant as a select: it pushes the
                    // value its condition picks (c ? x : y with c known, a getter's IsCaseSensitive ? Ordinal : ...).
                    case { Operation: CilOperation.Select }:
                        {
                            var condition = stack[^1];
                            var (whenTrue, whenTrueParameter) = (stack[^3], forwarded[^3]);
                            var (whenFalse, whenFalseParameter) = (stack[^2], forwarded[^2]);
                            stack.RemoveRange(stack.Count - 3, 3);
                            forwarded.RemoveRange(forwarded.Count - 3, 3);
                            if (condition is ScalarConstant.Int32 { Value: var picked })
                                Push(picked != 0 ? whenTrue : whenFalse, picked != 0 ? whenTrueParameter : whenFalseParameter);
                            else
                                Push(null);
                            break;
                        }
                    default:
                        // The next validated entry fixes the height: see above.
                        unmodeled = instruction;
                        break;
                }
            }

        }
        return result.ToImmutable();

        void Push(ScalarConstant? constant, int parameter = -1)
        {
            stack.Add(constant);
            forwarded.Add(parameter);
        }
    }

    // An empty character span the instruction at position pushes, with how many entries it pops: the load of a local
    // the two instructions before it initialized to default (Roslyn's default(ReadOnlySpan<char>)), ReadOnlySpan<char>.Empty,
    // or "" converted to ReadOnlySpan<char>. Null for anything else.
    private static int? EmptySpanProduced(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel? target)
    {
        var instruction = block[position];
        if (instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index local } && position >= 2 &&
            block[position - 2] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index initialized } &&
            initialized.Value == local.Value &&
            block[position - 1] is { Operation: CilOperation.InitializeObject, Operand: CilOperand.TypeIdentity { Value: var type } } &&
            type.CanonicalName is ReadOnlyCharSpan or CharSpan)
            return 0;
        if (instruction.Operation != CilOperation.Call || target?.DeclaringType.CanonicalName != ReadOnlyCharSpan) return null;
        if (target.Definition.Name == "get_Empty" && target.Signature.ParameterTypes.IsEmpty) return 0;
        return target.Definition.Name == "op_Implicit" && position >= 1 &&
            block[position - 1] is { Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: "" } }
            ? 1
            : null;
    }
}
