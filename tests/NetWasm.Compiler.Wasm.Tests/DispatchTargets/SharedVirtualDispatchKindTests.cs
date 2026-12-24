// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Wasm.Tests.DispatchTargets.DispatchFixtures;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.DispatchTargets;

public sealed class SharedVirtualDispatchKindTests
{
    // A site that shares calls its declaration's dispatch function, when the module has one; a plain call and one
    // constrained to a value type dispatch in place.
    [Theory]
    [InlineData(true, true, CilOperation.CallVirtual, false, true)]
    [InlineData(false, true, CilOperation.CallVirtual, false, false)]
    [InlineData(true, false, CilOperation.CallVirtual, false, false)]
    [InlineData(true, true, CilOperation.Call, false, false)]
    [InlineData(true, true, CilOperation.CallVirtual, true, false)]
    public void ASharingSiteCallsItsDeclarationsFunction(bool shares, bool planned, CilOperation operation, bool constrained, bool expected)
    {
        var method = Method(0x06000031, Reference("Base"), MethodSignatureModel.Create(CliValueKind.Void));
        var site = Site(method, new DispatchTargetModel(Reference("Receiver"), method));
        var policy = new Policy(shares);
        var functions = !planned ? ImmutableDictionary<string, WasmFunctionIndex>.Empty
            : ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(method.CanonicalName, new(500));
        var request = Request(method, [CliValueKind.ManagedReference], 1, operation, site: site,
            indices: new FunctionIndexMap([], [], [], []) { SharedVirtualDispatches = functions });
        if (constrained) request = request with { ConstrainedType = Value("Receiver") };

        var kind = new CallEmissionKindResolver(new FakeProgram(), new FakeIntrinsics(), policy).Resolve(request, new RecordingInstructionWriter());

        Assert.Equal(expected ? CallEmissionKind.SharedVirtualDispatch : CallEmissionKind.VirtualDispatch, kind);
        Assert.Equal(operation == CilOperation.CallVirtual && !constrained ? [site] : [], policy.Asked);
    }

    private sealed class Policy(bool shares) : ISharedVirtualDispatchPolicy
    {
        public List<DispatchCallSiteModel> Asked { get; } = [];

        public bool Shares(DispatchCallSiteModel site)
        {
            Asked.Add(site);
            return shares;
        }
    }
}
