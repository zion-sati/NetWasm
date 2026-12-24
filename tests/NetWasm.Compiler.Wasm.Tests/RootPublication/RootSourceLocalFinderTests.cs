// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class RootSourceLocalFinderTests
{
    private static MethodEmissionContext Context() => CreateMethodEmissionContext() with { LocalBase = 8 };

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EachKindOfSourceIsReadFromTheLocalThatHoldsIt(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var context = Context();
        var finder = new RootSourceLocalFinder(layouts);
        int Stack(int slot, CliValueKind kind) => WasmLocalLayoutPlanner.GetEvaluationStackLocal(context.StackLocals, slot, kind, layouts.Target);

        Assert.Equal(context.ArgumentLocal(2), finder.Find(context, new(RootSourceKind.Argument, 2)));
        Assert.Equal(context.ArgumentLocal(2), finder.Find(context, new(RootSourceKind.ManagedAddressArgument, 2)));
        Assert.Equal(11, finder.Find(context, new(RootSourceKind.Local, 3)));
        Assert.Equal(11, finder.Find(context, new(RootSourceKind.ManagedAddressLocal, 3)));
        Assert.Equal(Stack(1, CliValueKind.ManagedReference), finder.Find(context, new(RootSourceKind.EvaluationStack, 1)));
        Assert.Equal(Stack(1, CliValueKind.ManagedAddress), finder.Find(context, new(RootSourceKind.EvaluationStack, 1, 4)));
        Assert.Equal(Stack(2, CliValueKind.ManagedAddress), finder.Find(context, new(RootSourceKind.ManagedAddressEvaluationStack, 2)));
        Assert.Equal(context.ObjectTemporary, finder.Find(context, new(RootSourceKind.AllocationTemporary, 0)));
    }

    [Fact]
    public void ASourceThatLivesInNoLocalIsRejected()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new RootSourceLocalFinder(new RecordingLayoutProvider()).Find(Context(), new(RootSourceKind.StackStorageAnchor, 0)));

        Assert.Contains("Unknown root source StackStorageAnchor", failure.Message);
    }

    [Fact]
    public void RejectsAMissingLayout() =>
        Assert.Throws<ArgumentNullException>(() => new RootSourceLocalFinder(null!));
}
