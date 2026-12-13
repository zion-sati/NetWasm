// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Calls whose value-type result, returned in results, the next instruction in their block stores whole: to an array
// element, through an address, into an instance field, or into a value local kept in the frame. The call leaves the
// fields in the shape's lanes, and the store, after its own checks, writes them where the value goes with the padding
// zeroed, as a whole copy leaves it. Copying the call's temporary instead would read it back with wider loads than
// the stores that just wrote it, and such a load waits until those stores reach the cache. Nothing runs between the
// call and the store, so nothing else takes the lanes and nothing collects: a static field is left out, since its class
// constructor check can run code. A store another plan owns (an aggregate projection's, a lane's) is left to it, and a
// local in lanes or promoted has no frame slot to store into.
internal static class CallResultStores
{
    // storedType: the type a stelem, stobj or stfld stores; ownedStores: stores another plan emits; framedLocal: whether
    // a local keeps its value in its frame slot, which a whole stloc writes.
    public static ImmutableDictionary<int, (int Call, StructResultShape Shape)> Find(StructuredMethod method,
        Func<CliTypeIdentity, StructResultShape?> classify, Func<MethodInstanceModel, bool> returnsByConvention,
        Func<CilInstruction, CliTypeIdentity?> storedType, IReadOnlySet<int> ownedStores, Func<int, bool> framedLocal)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(classify);
        ArgumentNullException.ThrowIfNull(returnsByConvention);
        ArgumentNullException.ThrowIfNull(storedType);
        ArgumentNullException.ThrowIfNull(ownedStores);
        ArgumentNullException.ThrowIfNull(framedLocal);
        var stores = ImmutableDictionary.CreateBuilder<int, (int, StructResultShape)>();
        var locals = method.Header.LocalSignatureTypes;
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
                    !returnsByConvention(called) ||
                    classify(returned) is not { } shape)
                {
                    continue;
                }
                var store = instructions[index + 1];
                if (ownedStores.Contains(store.Offset)) continue;
                var stored = store.Operation switch
                {
                    CilOperation.StoreLocal when store.Operand is CilOperand.Index { Value: var local } &&
                        local < locals.Length && framedLocal(local) => locals[local],
                    CilOperation.StoreArrayElement or CilOperation.StoreObject or CilOperation.StoreField => storedType(store),
                    _ => null,
                };
                if (stored?.CanonicalName == returned.CanonicalName) stores.Add(store.Offset, (instructions[index].Offset, shape));
            }
        }
        return stores.ToImmutable();
    }
}
