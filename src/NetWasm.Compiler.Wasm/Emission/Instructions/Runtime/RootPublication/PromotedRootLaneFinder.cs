// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class PromotedRootLaneFinder(ICallArgumentLaneFinder callArguments) : IPromotedRootLaneFinder
{
    private readonly ICallArgumentLaneFinder _callArguments = callArguments ??
        throw new ArgumentNullException(nameof(callArguments));

    public int? Find(InstructionEmissionRequest request, RootSource source)
    {
        var context = request.Context;
        if (_callArguments.Find(request, source) is { } callLane) return callLane;
        // A reference field of an argument read in place is in the parameter that holds that field.
        if (source is { Kind: RootSourceKind.Argument, IsIndirect: true } &&
            context.InPlaceFieldArguments.TryGetValue(source.Index, out var inPlace))
        {
            for (var lane = 0; lane < inPlace.Shape.Fields.Length; lane++)
            {
                if (inPlace.Shape.Fields[lane].Offset != source.ByteOffset) continue;
                return inPlace.FirstParameter + lane;
            }
            throw new InvalidOperationException($"Argument {source.Index} in place has no field at {source.ByteOffset}.");
        }
        var kind = source.Kind switch
        {
            RootSourceKind.Argument => ManagedAggregateStorageKind.Argument,
            RootSourceKind.Local => ManagedAggregateStorageKind.Local,
            _ => (ManagedAggregateStorageKind?)null,
        };
        return source.IsIndirect && kind is { } storage &&
            context.ManagedAggregateValues.LaneLocals.TryGetValue(
                new(new(storage, source.Index), source.ByteOffset),
                out var local)
            ? local
            : null;
    }
}
