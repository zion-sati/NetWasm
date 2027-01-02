// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis;

internal sealed class CollectionBehaviorFingerprinter(
    ICollectionReturnPathAnalyzer returnPaths,
    IUnconditionalSafepointClassifier safepoints) : ICollectionBehaviorFingerprinter
{
    private readonly ICollectionReturnPathAnalyzer _returnPaths = returnPaths ?? throw new ArgumentNullException(nameof(returnPaths));
    private readonly IUnconditionalSafepointClassifier _safepoints = safepoints ?? throw new ArgumentNullException(nameof(safepoints));

    public InputFingerprint Fingerprint(ManagedMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var hash = new XxHash128();
        // A set: neither an order nor a repetition changes what callers rely on.
        var names = new SortedSet<string>(StringComparer.Ordinal);
        var instructions = body.Body.Instructions;
        // Whether the body allocates by itself: with the methods it calls, that decides which
        // methods allocate, and so every caller's safepoints.
        var allocates = false;
        foreach (var instruction in instructions)
        {
            if (!_safepoints.RequiresRootDecision(instruction)) continue;
            allocates = true;
            break;
        }
        Int(hash, allocates ? 1 : 0);
        // Whether it can return after collecting by itself (an allocation it can return after, a raise a handler that
        // returns takes), and what it calls or initializes at points it can return after: with the methods it calls, that
        // decides which methods return after collecting, and so whether a caller publishes its normal path's roots
        // around a call to it. Turning a throw after an allocation into a return changes nothing else here.
        var paths = _returnPaths.Analyze(body);
        var returnsAfterAllocating = false;
        foreach (var instruction in instructions)
        {
            if (!paths.ReturningOffsets.Contains(instruction.Offset)) continue;
            returnsAfterAllocating |= _safepoints.RequiresRootDecision(instruction);
            switch (instruction.Operand)
            {
                case CilOperand.MethodInstance method when instruction.Operation is CilOperation.Call or
                    CilOperation.CallVirtual or CilOperation.NewObject:
                    names.Add(method.Value.CanonicalName);
                    break;
                case CilOperand.Entity entity when instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or
                    CilOperation.NewObject or CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or
                    CilOperation.StoreStaticField:
                    names.Add(entity.Key.ToString());
                    break;
                case CilOperand.FieldInstance field when instruction.Operation is CilOperation.LoadStaticField or
                    CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField:
                    names.Add(field.Value.CanonicalName);
                    break;
            }
        }
        Int(hash, names.Count);
        foreach (var name in names) Text(hash, name);
        Int(hash, (paths.ReturnsAfterRaising ? 1 : 0) | (returnsAfterAllocating ? 2 : 0));
        var digest = hash.GetCurrentHashAsUInt128();
        return new((ulong)(digest >> 64), (ulong)digest);
    }

    private static void Int(XxHash128 hash, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.Append(bytes);
    }

    private static void Text(XxHash128 hash, string value)
    {
        Int(hash, value.Length);
        hash.Append(MemoryMarshal.AsBytes(value.AsSpan()));
    }
}
