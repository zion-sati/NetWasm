// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Follows each load of the argument to the instruction that takes it, with the facts and the consumer finder object
// replacement reads a body with: a use accepted here is one it can replace once the method is inlined. The body must
// neither store to the argument nor take its address, so each load gives the object. A load whose consumer is not found,
// as one that meets another value where paths join, is unknown.
internal sealed class ObjectArgumentUseReader(
    IExactArgumentBodyReader bodies,
    INonFallthroughEntryFinder entries,
    IObjectReplacementMethodReader methods,
    IStackValueConsumerFinder consumers,
    IObjectConsumerClassifier classifier) : IObjectArgumentUseReader
{
    private readonly IExactArgumentBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IObjectReplacementMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));
    private readonly IObjectConsumerClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));

    public ImmutableArray<ObjectArgumentUse> Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(exactType);
        if (_bodies.Read(method, argument, exactType) is not { } body) return default;
        var instructions = body.Instructions;
        var accesses = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index] is
            {
                Operation: CilOperation.LoadArgument or CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
                Operand: CilOperand.Index { Value: var accessed },
            } && accessed == argument).ToArray();
        if (accesses.Any(index => instructions[index].Operation != CilOperation.LoadArgument)) return default;
        var facts = _methods.Read(body, _entries.Find(body));
        var uses = ImmutableArray.CreateBuilder<ObjectArgumentUse>(accesses.Length);
        foreach (var load in accesses.Where(index => facts.EntryStacks.ContainsKey(instructions[index].Offset)))
        {
            if (ConsumerOf(facts, load) is not { } consumer ||
                _classifier.Classify(facts, load, consumer, exactType) is not { } use)
            {
                return default;
            }
            uses.Add(use);
        }
        return uses.ToImmutable();
    }
    // The consumer finder does not follow a return, so the one right after a load is read here.
    private int? ConsumerOf(ObjectReplacementMethod method, int load) =>
        method.Body.Instructions[load + 1] is { Operation: CilOperation.Return } returned && !method.Entries.Contains(returned.Offset)
            ? load + 1
            : _consumers.Find(method.Body.Instructions, method.Entries, load);
}
