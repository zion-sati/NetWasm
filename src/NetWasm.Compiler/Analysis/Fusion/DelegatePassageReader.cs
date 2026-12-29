// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A lambda's captured values are in an object that only its delegate holds. Where a callee that invokes the delegate is
// inlined, the call is of the lambda itself, and the object can go. Inlining a call is right whatever its arguments are, so
// the delegate's stores need no proof: a call opened in vain only costs its size, which the gain decides.
internal sealed class DelegatePassageReader(
    ICalledMethodResolver calledMethods,
    IDelegateMethodClassifier delegateMethods,
    IStackValueTakerFinder takers,
    IObjectConsumerClassifier classifier,
    IObjectPassageReader passages) : IDelegatePassageReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IDelegateMethodClassifier _delegateMethods = delegateMethods ?? throw new ArgumentNullException(nameof(delegateMethods));
    private readonly IStackValueTakerFinder _takers = takers ?? throw new ArgumentNullException(nameof(takers));
    private readonly IObjectConsumerClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IObjectPassageReader _passages = passages ?? throw new ArgumentNullException(nameof(passages));

    public DelegatePassage? Read(ObjectReplacementMethod method, int load)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Body.Instructions;
        if (TakerOf(method, load) is not { } creation || instructions[creation].Operation != CilOperation.NewObject ||
            _calledMethods.Resolve(instructions[creation]) is not { } constructor ||
            _delegateMethods.Classify(constructor) != DelegateMethodKind.Constructor)
        {
            return null;
        }
        var calls = ImmutableArray.CreateBuilder<ObjectCall>();
        foreach (var held in Loads(method, creation))
        {
            if (instructions[held].Operation == CilOperation.LoadLocalAddress) return null;
            if (_passages.Read(method, held, constructor.DeclaringType) is { } call)
            {
                // What the callee does with the object behind the delegate shows once it is inlined.
                calls.Add(call with { Opens = true });
            }
            else if (TakerOf(method, held) is not { } taker ||
                _classifier.Classify(method, held, taker, constructor.DeclaringType) is not { Kind: ObjectArgumentUseKind.Looked or ObjectArgumentUseKind.Invoked })
            {
                return null;
            }
        }
        return new(creation, calls.ToImmutable());
    }

    // Where the delegate is pushed: by its creation, or by the loads of the local the creation is stored in.
    private static ImmutableArray<int> Loads(ObjectReplacementMethod method, int creation)
    {
        var instructions = method.Body.Instructions;
        return instructions[creation + 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }
            ? [.. method.Accesses.Of(new HashSet<int> { local }).Where(index => instructions[index].Operation != CilOperation.StoreLocal)]
            : [creation];
    }

    private int? TakerOf(ObjectReplacementMethod method, int load) => _takers.Find(method.Body.Instructions, method.Entries, load)?.Index;
}
