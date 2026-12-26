// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

public sealed class AddressEscapeReaderTests
{
    private static readonly MethodInstanceModel Start = Method(1, Void, [To(Int32)]);
    private static readonly MethodInstanceModel Second = Method(2, Void, [To(Int32)]);
    private static readonly MethodInstanceModel Third = Method(3, Void, [To(Int32)]);
    private static readonly IntrinsicAddressClassifier Answered = new(Carriers, Given);
    private static readonly GivenCalleeReader Callees = new(Carriers, Called, Given);

    [Fact]
    public void AMethodAnswersWithThoseItGivesAnAddress()
    {
        var body = BodyOf(Start, static code => code.Argument(0).Call(Second).Int(1).Branch(CilOperation.BranchIfTrue, "end").Argument(0).Call(Third)
            .Label("end").Op(CilOperation.Return));

        Assert.Equal(["M2", "M3"], Reader(new Bodies(body)).Read(new(Start, false))!.Value.Select(static given => given.Callee.Definition.Name).Order());
    }

    [Fact]
    public void AMethodThatPutsAnAddressAwayAnswersForItself()
    {
        var body = BodyOf(Start, static code => code.Argument(0).Op(CilOperation.ConvertNativeUInt).Drop().Op(CilOperation.Return));

        Assert.NotNull(Reader(new Bodies(body)).Read(new(Start, false)));
        Assert.Null(Reader(new Bodies(body), escapes: new At(CilOperation.ConvertNativeUInt)).Read(new(Start, false)));
    }

    [Fact]
    public void AMethodThatGivesAnAddressToOneNobodyKnowsAnswersForItself()
    {
        var body = BodyOf(Start, static code => code.Argument(0).Typed(CilOperation.Constrained, Cell).Call(Second).Op(CilOperation.Return));

        Assert.Null(Reader(new Bodies(body)).Read(new(Start, false)));
    }

    [Fact]
    public void AMethodThatReadsARefStructAsAnotherTypeAnswersForItself()
    {
        var body = BodyOf(Start, static code => code.Of(ViewLocal).Typed(CilOperation.LoadObject, Native).Drop().Op(CilOperation.Return));

        Assert.Null(Reader(new Bodies(body)).Read(new(Start, false)));
    }

    [Fact]
    public void AMethodWithoutABodyAnswersForItself()
    {
        Assert.Null(Reader(new Bodies()).Read(new(Start, false)));
        Assert.Null(Reader(new Bodies()).Read(new(Method(4, Void, [To(Int32)], external: true), false)));
    }

    [Fact]
    public void AMethodTheCompilerAnswersForIsClassified()
    {
        var pointer = Method(5, Native, [To(Int32)]);
        var reader = Reader(new Bodies(), [Start, pointer]);

        Assert.Empty(reader.Read(new(Start, false))!.Value);
        Assert.Null(reader.Read(new(pointer, false)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (bodies, intrinsics) = (new Bodies(), new FieldLocalsKit.Intrinsics());

        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(null!, intrinsics, Answered, Graphs, Stacks, Callees, Retyped, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, null!, Answered, Graphs, Stacks, Callees, Retyped, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, intrinsics, null!, Graphs, Stacks, Callees, Retyped, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, intrinsics, Answered, null!, Stacks, Callees, Retyped, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, intrinsics, Answered, Graphs, null!, Callees, Retyped, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, intrinsics, Answered, Graphs, Stacks, null!, Retyped, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, intrinsics, Answered, Graphs, Stacks, Callees, null!, []));
        Assert.Throws<ArgumentNullException>(() => new AddressEscapeReader(bodies, intrinsics, Answered, Graphs, Stacks, Callees, Retyped, default));
    }

    private static AddressEscapeReader Reader(Bodies bodies, MethodInstanceModel[]? intrinsics = null, params IAddressEscapeDetector[] escapes) =>
        new(bodies, new FieldLocalsKit.Intrinsics(intrinsics ?? []), Answered, Graphs, Stacks, Callees, Retyped, [.. escapes]);

    private sealed class At(CilOperation operation) : IAddressEscapeDetector
    {
        public bool Detect(AddressedCode code, int index) => code.Block[index].Operation == operation;
    }
}
