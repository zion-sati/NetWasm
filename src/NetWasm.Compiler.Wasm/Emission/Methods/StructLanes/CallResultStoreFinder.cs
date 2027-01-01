// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// Calls whose value-type result, returned in results, the next instruction in their block stores whole: to an array
// element, through an address, into an instance field, or into a value local kept in the frame. The call leaves the
// fields in the shape's lanes, and the store, after its own checks, writes them where the value goes with the padding
// zeroed, as a whole copy leaves it. Copying the call's temporary instead would read it back with wider loads than
// the stores that just wrote it, and such a load waits until those stores reach the cache. Nothing runs between the
// call and the store, so nothing else takes the lanes and nothing collects. A store another plan owns (an aggregate projection's, a lane's) is left to it, and a
// local in lanes or promoted has no frame slot to store into.
internal sealed class CallResultStoreFinder(IStructResultClassifier classifier, IStructResultCallClassifier results,
    IWholeStoreTypeReader stores) : ICallResultStoreFinder
{
    private readonly IStructResultClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IStructResultCallClassifier _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly IWholeStoreTypeReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public ImmutableDictionary<int, (int Call, StructResultShape Shape)> Find(StructuredMethod method, IReadOnlySet<int> ownedStores,
        IReadOnlySet<int> unframedLocals)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(ownedStores);
        ArgumentNullException.ThrowIfNull(unframedLocals);
        var found = ImmutableDictionary.CreateBuilder<int, (int, StructResultShape)>();
        foreach (var block in method.Blocks.Values)
        {
            var instructions = block.Instructions;
            for (var index = 0; index + 1 < instructions.Length; index++)
            {
                if (instructions[index] is not
                    {
                        Operation: CilOperation.Call or CilOperation.CallVirtual,
                        Operand: CilOperand.MethodInstance { Value: var called }
                    } ||
                    called.Signature.ReturnSignatureType is not { StackKind: CliValueKind.ValueType } returned ||
                    !_results.ReturnsByConvention(called) ||
                    _classifier.Classify(returned) is not { } shape)
                {
                    continue;
                }
                var store = instructions[index + 1];
                if (_stores.Read(method, store, ownedStores, unframedLocals)?.CanonicalName == returned.CanonicalName)
                {
                    found.Add(store.Offset, (instructions[index].Offset, shape));
                }
            }
        }
        return found.ToImmutable();
    }
}
