// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// An object that is thrown, returned, stored in another or passed to a method that keeps it stays one, so its constructor
// need not be opened to find out. What takes an object that waits on the stack across a branch is not known here.
internal sealed class StayingObjectReader(
    INonFallthroughEntryFinder entries,
    IObjectReplacementMethodReader methods,
    IStackHoldReader holds,
    IStackValueTakerFinder takers,
    IObjectConsumerClassifier classifier,
    IObjectPassageReader passages) : IStayingObjectReader
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IObjectReplacementMethodReader _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IStackHoldReader _holds = holds ?? throw new ArgumentNullException(nameof(holds));
    private readonly IStackValueTakerFinder _takers = takers ?? throw new ArgumentNullException(nameof(takers));
    private readonly IObjectConsumerClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IObjectPassageReader _passages = passages ?? throw new ArgumentNullException(nameof(passages));

    public IReadOnlyList<int> Read(CilMethodBody body, IReadOnlyList<int> constructions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(constructions);
        if (constructions.Count == 0) return constructions;
        var method = _methods.Read(body, _entries.Find(body));
        return [.. constructions.Where(made => Stays(method, made))];
    }

    private bool Stays(ObjectReplacementMethod method, int made)
    {
        var instructions = method.Body.Instructions;
        var type = ((CilOperand.MethodInstance)instructions[made].Operand).Value.DeclaringType;
        var isStored = instructions[made + 1].Operation == CilOperation.StoreLocal && !method.Entries.Contains(instructions[made + 1].Offset);
        return isStored
            ? method.Accesses.Of(new HashSet<int> { ((CilOperand.Index)instructions[made + 1].Operand).Value })
                .Where(access => instructions[access].Operation == CilOperation.LoadLocal).All(load => IsKept(method, load, type))
            : IsKept(method, made, type);
    }

    private bool IsKept(ObjectReplacementMethod method, int load, CliTypeIdentity type)
    {
        if (_takers.Find(method.Body.Instructions, method.Entries, load) is not { Index: var taker })
        {
            return _holds.OutlivesBlock(method.Body.Instructions, method.Entries, load);
        }
        // A local that gets the object as well is read once the copies are gone, what asks for the class is answered, and a
        // delegate made of the object may go with it.
        if (method.Body.Instructions[taker] is
        { Operation: CilOperation.StoreLocal or CilOperation.CastClass or CilOperation.IsInstance or CilOperation.GetObjectType } or
        { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value.Definition.HasManagedBody: false } }) return true;
        return _classifier.Classify(method, load, taker, type) is { Kind: var kind } &&
            (kind is ObjectArgumentUseKind.Field or ObjectArgumentUseKind.Looked || _passages.Read(method, load, type) is not null);
    }
}
