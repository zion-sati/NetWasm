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

public sealed class DelegateAdapterPlanReaderTests
{
    private readonly IDelegateAdapterPlanReader _reader = Assert.IsAssignableFrom<IDelegateAdapterPlanReader>(new DelegateAdapterPlanReader());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsThePlanOfTheFactoryTheRequestCalls(bool supported)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var factory = Method("Factory", supported ? CliValueKind.ManagedReference : CliValueKind.I4,
            parameters: [CliValueKind.ManagedReference]);
        var plan = Plan(factory, supported);

        var read = _reader.Read(fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, plan));

        Assert.Same(plan, read);
    }

    // An unsupported adapter's factory may return anything: its call never returns.
    [Fact]
    public void AnUnsupportedPlanAcceptsAScalarFactoryResult()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var factory = Method("Factory", CliValueKind.I4, parameters: [CliValueKind.ManagedReference]);

        Assert.NotNull(_reader.Read(fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, Plan(factory, false))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AMissingOrContradictoryPlanIsARuntimeContractError(int defect)
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(false);
        var factory = Method("Factory", defect == 3 ? CliValueKind.I4 : CliValueKind.ManagedReference,
            parameters: [defect == 2 ? CliValueKind.I4 : CliValueKind.ManagedReference]);
        var plan = defect == 1
            ? Plan(Method("Other", CliValueKind.ManagedReference, Type("Other")), true)
            : Plan(factory, true);
        var request = fixture.Request(RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, factory, defect == 0 ? null : plan);

        var error = Assert.Throws<CompilerException>(() => _reader.Read(request));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
    }

    private static ObjectArrayDelegateAdapterPlan Plan(NetWasm.Compiler.Core.MethodInstanceModel factory, bool supported) =>
        new(factory, Type("Delegate"), Method("Invoke", CliValueKind.I4), Method("Adapter", CliValueKind.I4), supported);
}
