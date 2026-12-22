// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.ExpressionIntrinsicEmissionFixture;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class DelegateAdapterUnsupportedEmitterTests
{
    [Fact]
    public void CallsTheRejectionTargetThenTraps()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var factory = Method("Factory", CliValueKind.ManagedReference, parameters: [CliValueKind.ManagedReference]);
        var plan = new ObjectArrayDelegateAdapterPlan(
            factory, Type("Delegate"), Method("Invoke", CliValueKind.I4), Method("Adapter", CliValueKind.I4), false);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, plan);

        Assert.IsAssignableFrom<IDelegateAdapterUnsupportedEmitter>(new DelegateAdapterUnsupportedEmitter())
            .Emit(request, fixture.Writer, plan);

        Assert.Equal<WasmInstruction>(
            [Local(WasmOpcodes.Call, 71), WasmInstruction.NoOperand(WasmOpcodes.Unreachable)],
            fixture.Code);
        Assert.Equal([plan.Target], fixture.Functions.Methods);
    }
}
