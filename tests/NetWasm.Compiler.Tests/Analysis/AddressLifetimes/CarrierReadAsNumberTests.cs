// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

using static AddressLifetimesKit;

// Each method puts the address it is given into its own View, reads the View's memory as a number and leaves the number
// with its caller, so the address outlives the call.
public sealed class CarrierReadAsNumberTests
{
    private static readonly MethodInstanceModel Start = Method(1, Void, [To(Int32), To(Native)]);
    private static readonly MethodInstanceModel Cast = Method(2, To(Native), [To(View)]);
    private static readonly MethodInstanceModel Take = Method(3, Void, [To(Native), To(Native)]);

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void TheAddressOutlivesTheCall(string shape)
    {
        var write = Cases[shape];
        var bodies = new Bodies(
            BodyOf(Start, code => write(code.Of(ViewLocal).Argument(0).Op(CilOperation.StoreField, First)).Op(CilOperation.Return)),
            BodyOf(Cast, static code => code.Argument(0).Op(CilOperation.Return)),
            BodyOf(Take, static code => code.Argument(1).Argument(0).Typed(CilOperation.LoadObject, Native).Typed(CilOperation.StoreObject, Native)
                .Op(CilOperation.Return)));
        var answers = new SpreadingAnswerReader<AddressedCallee>(new AddressEscapeReader(
            bodies, new FieldLocalsKit.Intrinsics([]), new IntrinsicAddressClassifier(Carriers, Given), Graphs, Stacks,
            new GivenCalleeReader(Carriers, Called, Given), Retyped,
            [
                new ConvertedAddressDetector(new StackEffectResolver(Called), ArgumentTypes),
                new StoredAddressDetector(Carriers, Fields, Called, Given, new OwnVariablePartReader(Fields, Parts, ArgumentTypes), Parts),
            ]));

        Assert.True(new CallAddressLifetimeReader(Carriers, answers).Outlives(Start));
    }

    private static CilBuilder Leave(CilBuilder code) => code.Typed(CilOperation.LoadObject, Native).Set(NativeLocal)
        .Argument(1).Get(NativeLocal).Typed(CilOperation.StoreObject, Native);

    private static readonly Dictionary<string, Func<CilBuilder, CilBuilder>> Cases = new()
    {
        ["directly"] = static code => Leave(code.Of(ViewLocal)),
        ["through a field of another type"] = static code => Leave(code.Of(ViewLocal).Op(CilOperation.LoadFieldAddress, Number)),
        ["through a local of another type"] = static code => Leave(code.Of(ViewLocal).Set(AddressLocal).Get(AddressLocal)),
        ["through a method that gives it back as another type"] = static code => Leave(code.Of(ViewLocal).Call(Cast)),
        ["by a method that takes it as another type"] = static code => code.Of(ViewLocal).Argument(1).Call(Take),
        ["at an offset"] = static code => Leave(code.Of(ViewLocal).Int(0).Op(CilOperation.Add)),
        ["past a branch"] = static code => Leave(code.Of(ViewLocal).Int(1).Branch(CilOperation.BranchIfTrue, "on").Label("on")),
    };
}
