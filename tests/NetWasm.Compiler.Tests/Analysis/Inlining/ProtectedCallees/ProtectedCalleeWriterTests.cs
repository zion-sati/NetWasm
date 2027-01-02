// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Inlining.Expansion;
using NetWasm.Compiler.Analysis.Inlining.Forwarding;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Inlining.Expansion;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ProtectedCallees;

// The caller has one local, so the held values take the locals from 1.
public sealed class ProtectedCalleeWriterTests
{
    private readonly Callees _callees = new();

    [Fact]
    public void ACallThatHoldsNothingIsWrittenAsItIs()
    {
        var output = ExpansionShapes.Output();
        var call = ExpansionShapes.Inlined(Callee(Integer)) with { Site = new([]) };

        new ProtectedCalleeWriter(_callees).Write(call, output);

        Assert.Same(call, _callees.Call);
        Assert.Equal([ExpansionShapes.Made(CilOperation.Pop)], ExpansionShapes.Written(output));
        Assert.Equal([Integer], output.LocalTypes);
    }

    // The result waits in a local too, as the held values go back below it.
    [Fact]
    public void TheHeldValuesReturnBelowTheResult()
    {
        var output = Write(ExpansionShapes.Inlined(Callee(Other)));

        Assert.Equal([Integer, Point, Integer, Other], output.LocalTypes);
        Assert.Equal(
            [
                Made(CilOperation.StoreLocal, 3), Made(CilOperation.LoadLocal, 1), Made(CilOperation.LoadLocal, 2),
                Made(CilOperation.LoadLocal, 3),
            ],
            ExpansionShapes.Written(output)[1..]);
        Assert.Equal(1, _callees.Call!.Held.FirstLocal);
        Assert.Equal([Point, Integer], _callees.Call.Held.Types);
    }

    // A later call may not take over the load of a value that waited.
    [Fact]
    public void TheInstructionsThatPushedTheHeldValuesAreNoted()
    {
        var output = ExpansionShapes.Output();
        var load = I(7, CilOperation.LoadLocal, Local(0));

        new ProtectedCalleeWriter(_callees).Write(
            ExpansionShapes.Inlined(Callee(Integer)) with { Site = new([Point]) { Producers = [load] } }, output);

        Assert.True(output.Holds(load));
        Assert.False(output.Holds(load with { Offset = 8 }));
    }

    // A method that returns nothing and a constructor whose value went to its own local leave the stack as it was.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutAResultOnlyTheHeldValuesReturn(bool constructs)
    {
        var output = Write(constructs
            ? ExpansionShapes.Inlined(Plan(Instance(".ctor", false), Body([], [I(0, CilOperation.Return)])), instance: new ConstructedInstance(0, 4))
            : ExpansionShapes.Inlined(Callee(CliTypeIdentity.FromStackKind(CliValueKind.Void))));

        Assert.Equal([Integer, Point, Integer], output.LocalTypes);
        Assert.Equal([Made(CilOperation.LoadLocal, 1), Made(CilOperation.LoadLocal, 2)], ExpansionShapes.Written(output)[1..]);
    }

    [Fact]
    public void AConstructedValueIsAResultOfItsOwnType()
    {
        var output = Write(ExpansionShapes.Inlined(
            Plan(Instance(".ctor", false), Body([], [I(0, CilOperation.Return)])), instance: new ConstructedInstance(0, null)));

        Assert.Equal(Point, output.LocalTypes[^1]);
        Assert.Equal(4, output.LocalTypes.Count);
    }

    [Fact]
    public void ItNeedsItsInputs()
    {
        var writer = new ProtectedCalleeWriter(_callees);
        var call = ExpansionShapes.Inlined(Callee(Integer));
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, ExpansionShapes.Output()));
        Assert.Throws<ArgumentNullException>(() => writer.Write(call with { Site = new([]) }, null!));
        Assert.Throws<ArgumentNullException>(() => writer.Write(call, ExpansionShapes.Output()));
    }

    private InliningOutput Write(InlinedCall call)
    {
        var output = ExpansionShapes.Output();
        new ProtectedCalleeWriter(_callees).Write(call with { Site = new([Point, Integer]) }, output);
        return output;
    }

    private static CilInstruction Made(CilOperation operation, int local) => ExpansionShapes.Made(operation, Local(local));

    private static ManagedInliningPlan Callee(CliTypeIdentity result) => Plan(
        Instance(InliningShapes.Method("Callee", 0, true) with { Signature = MethodSignatureModel.Create(result, []) }),
        Body([], [I(0, CilOperation.Return)]));

    private sealed class Callees : ICalleeWriter
    {
        internal InlinedCall? Call { get; private set; }

        public void Write(InlinedCall call, InliningOutput output)
        {
            Call = call;
            output.Add(call.Synthesize(CilOperation.Pop, new CilOperand.None()));
        }
    }
}
