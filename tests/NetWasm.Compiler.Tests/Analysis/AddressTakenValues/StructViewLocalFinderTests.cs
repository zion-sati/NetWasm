// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Core.CilOperation;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.StructViewBodies;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The struct locals a body uses only as another struct of their size, over in-memory bodies shaped as inlined
// Matrix4x4 operators leave them: a Matrix local whose every use is a view of it as Impl (through AsRef or not), a
// clear, a view load into it or a copy to or from another such local takes Impl, and each such use is rewritten to
// read it as Impl (the views go). Any other use, a join, a group without exactly one target of its size, or locals that view each
// other keeps every type. The retyped bodies validate.
public sealed class StructViewLocalFinderTests
{
    [Fact]
    public void AViewOfTheLocalIsItsOwnAddress() => AssertRetyped(
        Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType)
            .Local(StoreLocal, 0).Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()),
        Body([Impl], code => code.Local(LoadArgumentAddress, 0).Op(Nop).Op(LoadObject, ImplType)
            .Local(StoreLocal, 0).Local(LoadLocalAddress, 0).Op(Nop).Op(LoadObject, ImplType).Return()));

    // Unsafe.As(ref Unsafe.AsRef(in m)), as Matrix4x4.AsImpl() reads its receiver: both calls go and the address
    // is m's own.
    [Fact]
    public void AViewThroughAsRefIsTheLocalsOwnAddress() => AssertRetyped(
        Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType)
            .Local(StoreLocal, 0).Local(LoadLocalAddress, 0).Op(Call, MatrixRef).Op(Call, MatrixAsImpl)
            .Op(LoadObject, ImplType).Return()),
        Body([Impl], code => code.Local(LoadArgumentAddress, 0).Op(Nop).Op(LoadObject, ImplType)
            .Local(StoreLocal, 0).Local(LoadLocalAddress, 0).Op(Nop).Op(Nop).Op(LoadObject, ImplType).Return()));

    // Impl i = source; Matrix m = i as Matrix: the load into m is i's value, and i keeps its type.
    [Fact]
    public void AViewLoadOfAnImplLocalIsThatLocalsValue() => AssertRetyped(
        Body([Impl, Matrix], code => code.Local(LoadArgument, 0).Local(StoreLocal, 0)
            .Local(LoadLocalAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType).Local(StoreLocal, 1)
            .Local(LoadLocalAddress, 1).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()),
        Body([Impl, Impl], code => code.Local(LoadArgument, 0).Local(StoreLocal, 0)
            .Local(LoadLocal, 0).Op(Nop).Op(Nop).Local(StoreLocal, 1)
            .Local(LoadLocalAddress, 1).Op(Nop).Op(LoadObject, ImplType).Return()));

    // m = default clears the same bytes as an Impl.
    [Fact]
    public void AClearClearsTheTargetsBytes() => AssertRetyped(
        Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType)
            .Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()),
        Body([Impl], code => code.Local(LoadLocalAddress, 0).Op(InitializeObject, ImplType)
            .Local(LoadLocalAddress, 0).Op(Nop).Op(LoadObject, ImplType).Return()));

    // A view whose address is written to, or read under volatile., goes the same way; the access stays.
    [Fact]
    public void AViewTakenOtherwiseIsTheLocalsAddress() => AssertRetyped(
        Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(InitializeObject, ImplType)
            .Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(CilOperation.Volatile).Op(LoadObject, ImplType).Return()),
        Body([Impl], code => code.Local(LoadLocalAddress, 0).Op(Nop).Op(InitializeObject, ImplType)
            .Local(LoadLocalAddress, 0).Op(Nop).Op(CilOperation.Volatile).Op(LoadObject, ImplType).Return()));

    // Matrix a = source as Matrix; Matrix b = a; return b as Impl: the copy joins them, and both take Impl.
    [Fact]
    public void CopiedLocalsTakeTheTargetTogether() => AssertRetyped(
        Body([Matrix, Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType)
            .Local(StoreLocal, 0).Local(LoadLocal, 0).Local(StoreLocal, 1)
            .Local(LoadLocalAddress, 1).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()),
        Body([Impl, Impl], code => code.Local(LoadArgumentAddress, 0).Op(Nop).Op(LoadObject, ImplType)
            .Local(StoreLocal, 0).Local(LoadLocal, 0).Local(StoreLocal, 1)
            .Local(LoadLocalAddress, 1).Op(Nop).Op(LoadObject, ImplType).Return()));

    // Copies in any order, d = c before c = b and b = a, still make one group.
    [Fact]
    public void AChainOfCopiesIsOneGroup() => AssertRetyped(
        Body([Matrix, Matrix, Matrix, Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfFalse, "rest")
            .Local(LoadLocal, 2).Local(StoreLocal, 3).Local(LoadLocalAddress, 3).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType)
            .Return()
            .Label("rest")
            .Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType).Local(LoadLocal, 0).Local(StoreLocal, 1)
            .Local(LoadLocal, 1).Local(StoreLocal, 2).Local(LoadLocalAddress, 2).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType)
            .Return()),
        Body([Impl, Impl, Impl, Impl], code => code.Local(LoadArgument, 2).Branch(BranchIfFalse, "rest")
            .Local(LoadLocal, 2).Local(StoreLocal, 3).Local(LoadLocalAddress, 3).Op(Nop).Op(LoadObject, ImplType)
            .Return()
            .Label("rest")
            .Local(LoadLocalAddress, 0).Op(InitializeObject, ImplType).Local(LoadLocal, 0).Local(StoreLocal, 1)
            .Local(LoadLocal, 1).Local(StoreLocal, 2).Local(LoadLocalAddress, 2).Op(Nop).Op(LoadObject, ImplType)
            .Return()));

    // m read as Impl, then a use that is not one: m keeps Matrix.
    public static TheoryData<string> OtherUses() =>
    [
        "address passed on", "address read whole", "AsRef passed on", "initobj of another type", "value taken whole",
        "stored from an argument", "stored from a volatile load", "stored from an argument's address", "copied into a kept local",
        "an argument stored first",
    ];

    [Theory]
    [MemberData(nameof(OtherUses))]
    public void AnyOtherUseKeepsTheLocal(string use)
    {
        var body = Body([Matrix, Matrix], code =>
        {
            code.Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType);
            if (use == "an argument stored first") code.Local(LoadArgument, 1).Local(StoreLocal, 0);
            code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Op(Pop);
            return use switch
            {
                "address passed on" => code.Local(LoadLocalAddress, 0).Op(Call, MatrixOther).Op(LoadObject, ImplType).Return(),
                "address read whole" => code.Local(LoadLocalAddress, 0).Op(LoadObject, MatrixType).Op(Pop).Local(LoadArgument, 0).Return(),
                "AsRef passed on" => code.Local(LoadLocalAddress, 0).Op(Call, MatrixRef).Op(Call, MatrixOther).Op(LoadObject, ImplType).Return(),
                "initobj of another type" => code.Local(LoadLocalAddress, 0).Op(InitializeObject, ImplType).Local(LoadArgument, 0).Return(),
                "value taken whole" => code.Local(LoadLocal, 0).Op(Pop).Local(LoadArgument, 0).Return(),
                "stored from an argument" or "an argument stored first" =>
                    code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadArgument, 0).Return(),
                "stored from a volatile load" => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(CilOperation.Volatile)
                    .Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return(),
                "stored from an argument's address" => code.Local(LoadArgumentAddress, 1).Op(LoadObject, MatrixType).Local(StoreLocal, 0)
                    .Local(LoadArgument, 0).Return(),
                _ => code.Local(LoadLocal, 0).Local(StoreLocal, 1).Local(LoadLocal, 1).Op(Pop).Local(LoadArgument, 0).Return(),
            };
        });

        Assert.Empty(Find(body).Locals);
    }

    // A value that two paths bring, or an address or AsRef that goes to a join, is not followed.
    public static TheoryData<string> Joins() => ["stored value", "copied value", "address", "AsRef"];

    [Theory]
    [MemberData(nameof(Joins))]
    public void AUseThroughAJoinKeepsTheLocal(string use)
    {
        var body = Body([Matrix, Matrix, Matrix], code =>
        {
            code.Local(LoadLocalAddress, 1).Op(InitializeObject, MatrixType);
            code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Op(Pop);
            code.Local(LoadArgument, 2).Branch(BranchIfTrue, "other");
            switch (use)
            {
                case "stored value":
                    code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType).Branch(Branch, "join")
                        .Label("other").Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType)
                        .Label("join").Local(StoreLocal, 0);
                    break;
                case "copied value":
                    code.Local(LoadLocal, 0).Branch(Branch, "join").Label("other").Local(LoadLocal, 1)
                        .Label("join").Local(StoreLocal, 2);
                    break;
                case "address":
                    code.Local(LoadLocalAddress, 0).Branch(Branch, "join").Label("other").Local(LoadLocalAddress, 1)
                        .Label("join").Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Op(Pop);
                    break;
                default:
                    code.Local(LoadLocalAddress, 0).Op(Call, MatrixRef).Branch(Branch, "join").Label("other")
                        .Local(LoadLocalAddress, 1).Op(Call, MatrixRef)
                        .Label("join").Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Op(Pop);
                    break;
            }
            return code.Local(LoadArgument, 0).Return();
        });

        Assert.DoesNotContain(Find(body).Locals, local => local.Local == 0);
    }

    // A use no path reaches has no stack to read: the local keeps its type.
    [Fact]
    public void AnUnreachableUseKeepsTheLocal()
    {
        var body = Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()
            .Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType).Local(StoreLocal, 0)
            .Local(LoadArgument, 0).Return());

        Assert.Empty(Find(body).Locals);
    }

    // Views as two types, as itself, as a type of another size, a local of no plain size, or no view at all (only a
    // load into it and a clear): no target.
    public static TheoryData<string> Targets() => ["two targets", "itself", "another size", "no plain size", "no view"];

    [Theory]
    [MemberData(nameof(Targets))]
    public void AGroupNeedsOneTargetOfItsSize(string shape)
    {
        var body = shape switch
        {
            "two targets" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(Pop)
                .Local(LoadLocalAddress, 0).Op(Call, MatrixAsLanes).Op(Pop).Local(LoadArgument, 0).Return()),
            "itself" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsMatrix).Op(Pop)
                .Local(LoadArgument, 0).Return()),
            "another size" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsWide).Op(Pop)
                .Local(LoadArgument, 0).Return()),
            "no plain size" => Body([Opaque], code => code.Local(LoadLocalAddress, 0).Op(Call, OpaqueAsImpl).Op(Pop)
                .Local(LoadArgument, 0).Return()),
            _ => Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType)
                .Local(StoreLocal, 0).Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType).Local(LoadArgument, 0).Return()),
        };

        Assert.Same(StructViewRetype.None, Find(body));
    }

    // Impl i, read only as Matrix into m, and m, read only as Impl: retyping both would swap them; neither changes.
    [Fact]
    public void LocalsThatViewEachOtherKeepTheirTypes()
    {
        var body = Body([Impl, Matrix], code => code.Local(LoadLocalAddress, 0).Op(InitializeObject, ImplType)
            .Local(LoadLocalAddress, 0).Op(Call, ImplAsMatrix).Op(LoadObject, MatrixType).Local(StoreLocal, 1)
            .Local(LoadLocalAddress, 1).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return());

        Assert.Same(StructViewRetype.None, Find(body));
    }

    [Fact]
    public void EveryCollaboratorAndInputIsRequired()
    {
        var body = Body([Matrix], code => code.Local(LoadArgument, 0).Return());
        var validated = Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
        var origins = new StackValueOriginAnalysis().Analyze(validated);
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalFinder(null!, new Sizes()));
        Assert.Throws<ArgumentNullException>(() => new StructViewLocalFinder(new StructViewUseReader(new Intrinsics()), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, validated, origins));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, null!, origins));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, validated, null!));
    }

    private static void AssertRetyped(CilMethodBody body, CilMethodBody expected)
    {
        var retype = Find(body);
        var instructions = body.Instructions.ToArray();
        foreach (var (index, instruction) in retype.Edits) instructions[index] = instruction;
        var types = body.LocalSignatureTypes.ToArray();
        foreach (var (local, type) in retype.Locals) types[local] = type;

        Assert.Equal(expected.Instructions.Select(static instruction => (instruction.Operation, instruction.Operand)),
            instructions.Select(static instruction => (instruction.Operation, instruction.Operand)));
        Assert.Equal(expected.LocalSignatureTypes, types);
        Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(
            body with { Instructions = [.. instructions], LocalSignatureTypes = [.. types] }));
    }

    private static StructViewRetype Find(CilMethodBody body)
    {
        var read = Analyze(body);
        return Finder().Find(body, read.Validated, read.Origins);
    }

    private static StructViewLocalFinder Finder() => new(new StructViewUseReader(new Intrinsics()), new Sizes());
}
