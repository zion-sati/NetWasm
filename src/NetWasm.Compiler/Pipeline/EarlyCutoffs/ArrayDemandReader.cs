// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// They are static methods of System.Array. An edit can't bring a call of the first one, since an intrinsic is no method to append.
internal sealed class ArrayDemandReader(ITypeFinderFactory types, IIntrinsicDemandReader demands, IProgramItemHasher hasher) : IArrayDemandReader
{
    private readonly ITypeFinderFactory _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IIntrinsicDemandReader _demands = demands ?? throw new ArgumentNullException(nameof(demands));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public RuntimeIntrinsicDemands Read(EarlyCutoffRequest request, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(metadata);
        var array = _types.Create(request.Metadata).FindType("System.Array", "arrays made by Type");
        var known = new RuntimeIntrinsicDemands();
        foreach (var method in array.Methods.Select(metadata.Methods.GetMethod).Where(static method => method.IsStatic))
        {
            if (!metadata.Intrinsics.TryGetIntrinsic(method.Key, out var intrinsic)) continue;
            var called = new MethodInstanceModel(method, CliTypeIdentity.FromDefinition(array), [], method.Signature);
            var item = _hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(new ReachabilityMethodReference(CilOperation.Call, called)));
            if (request.Inputs.Previous.Items.Contains(item)) known = _demands.Read(known, called, intrinsic);
        }
        return known;
    }
}
