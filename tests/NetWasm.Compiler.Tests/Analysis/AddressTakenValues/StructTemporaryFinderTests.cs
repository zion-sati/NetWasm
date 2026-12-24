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

// Struct locals that only carry one value to the read after their store, over in-memory bodies of
// static Matrix Run(Impl source, Matrix other, int flag): the finder names the store, the read and the clears; any other
// use of the local, a prefixed store, an address that reaches the store through a dup, a view or a block boundary, or a
// clear another path enters at its initobj leaves the local unnamed.
public sealed class StructTemporaryFinderTests
{
    public static TheoryData<string> Forwarded() =>
    [
        "constructed through its address",
        "stored by stloc",
        "nops before the read",
        "cleared after the read",
        "two temporaries",
    ];

    // Each body with the operations it becomes once the instructions found are nops.
    private static (CilMethodBody Body, CilOperation[] Result) Case(string shape) => shape switch
    {
        // new Matrix(..) inlined over `this = other`: ldloca; initobj; ldloca; <value>; stobj; ldloc; ret.
        "constructed through its address" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType)
            .Local(LoadLocalAddress, 0).Local(LoadArgument, 1).Op(StoreObject, MatrixType).Local(LoadLocal, 0).Return()),
            [Nop, Nop, Nop, LoadArgument, Nop, Nop, Return]),
        "stored by stloc" => (Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Return()),
            [LoadArgument, Nop, Nop, Return]),
        "nops before the read" => (Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Op(Nop)
            .Local(LoadLocal, 0).Return()), [LoadArgument, Nop, Nop, Nop, Return]),
        "cleared after the read" => (Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0)
            .Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType).Return()), [LoadArgument, Nop, Nop, Nop, Nop, Return]),
        "two temporaries" => (Body([Matrix, Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0)
            .Op(Pop).Local(LoadLocalAddress, 1).Local(LoadArgument, 1).Op(StoreObject, MatrixType).Local(LoadLocal, 1).Return()),
            [LoadArgument, Nop, Nop, Pop, Nop, LoadArgument, Nop, Nop, Return]),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    // The instructions found are exactly those the case turns into nops, in body order, and the body without them
    // still validates.
    [Theory]
    [MemberData(nameof(Forwarded))]
    public void ALocalThatOnlyCarriesItsValueIsFound(string shape)
    {
        var (body, result) = Case(shape);

        var found = Finder().Find(body);

        Assert.Equal(Enumerable.Range(0, result.Length).Where(index =>
            result[index] == Nop && body.Instructions[index].Operation != Nop), found);
        var rewritten = body with
        {
            Instructions = [.. body.Instructions.Select((instruction, index) =>
                found.Contains(index) ? instruction with { Operation = Nop, Operand = new CilOperand.None() } : instruction)],
        };
        Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(rewritten));
    }

    public static TheoryData<string> Kept() =>
    [
        "read twice",
        "stored twice",
        "stored both ways",
        "addressed for a load",
        "read later",
        "read first",
        "read at a branch target",
        "stored through a view",
        "volatile store",
        "unaligned store",
        "address duplicated",
        "address across blocks",
        "pinned",
        "primitive",
        "clear entered at its initobj",
    ];

    private static CilMethodBody KeptBody(string shape) => shape switch
    {
        "read twice" => Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Op(Pop)
            .Local(LoadLocal, 0).Return()),
        "stored twice" => Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadArgument, 1)
            .Local(StoreLocal, 0).Local(LoadLocal, 0).Return()),
        "stored both ways" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Local(LoadArgument, 1).Op(StoreObject, MatrixType)
            .Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Return()),
        "addressed for a load" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(LoadObject, MatrixType).Op(Pop)
            .Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Return()),
        "read later" => Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadArgument, 2).Op(Pop)
            .Local(LoadLocal, 0).Return()),
        "read first" => Body([Matrix], code => code.Local(LoadLocal, 0).Op(Pop).Local(LoadArgument, 1).Local(StoreLocal, 0)
            .Local(LoadArgument, 1).Return()),
        "read at a branch target" => Body([Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfTrue, "read")
            .Local(LoadArgument, 1).Local(StoreLocal, 0).Label("read").Local(LoadLocal, 0).Return()),
        "stored through a view" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Local(LoadArgument, 0)
            .Op(StoreObject, ImplType).Local(LoadLocal, 0).Return()),
        "volatile store" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Local(LoadArgument, 1).Op(CilOperation.Volatile)
            .Op(StoreObject, MatrixType).Local(LoadLocal, 0).Return()),
        "unaligned store" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Local(LoadArgument, 1)
            .Op(Unaligned, new CilOperand.Index(1)).Op(StoreObject, MatrixType).Local(LoadLocal, 0).Return()),
        "address duplicated" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Duplicate).Op(InitializeObject, MatrixType)
            .Local(LoadArgument, 1).Op(StoreObject, MatrixType).Local(LoadLocal, 0).Return()),
        "address across blocks" => Body([Matrix], code => code.Local(LoadLocalAddress, 0).Local(LoadArgument, 2)
            .Branch(BranchIfTrue, "other").Local(LoadArgument, 1).Branch(Branch, "store").Label("other").Local(LoadArgument, 1)
            .Label("store").Op(StoreObject, MatrixType).Local(LoadLocal, 0).Return()),
        "pinned" => Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Return()) with
        {
            PinnedLocals = [0],
        },
        "primitive" => Body([StructViewBodies.Int32], code => code.Local(LoadArgument, 2).Local(StoreLocal, 0).Local(LoadLocal, 0).Op(Pop)
            .Local(LoadArgument, 1).Return()),
        // Local 1's address reaches the initobj that clears local 0, by another path.
        "clear entered at its initobj" => Body([Matrix, Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfTrue, "own")
            .Local(LoadLocalAddress, 1).Branch(Branch, "clear").Label("own").Local(LoadLocalAddress, 0).Label("clear")
            .Op(InitializeObject, MatrixType).Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadLocal, 0).Return()),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    [Theory]
    [MemberData(nameof(Kept))]
    public void ALocalWithAnyOtherUseIsNotFound(string shape)
    {
        var body = KeptBody(shape);
        Validator().Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));

        Assert.Empty(Finder().Find(body));
    }

    // A body with no struct local whose use counts fit is not validated; one with such a local is, once.
    [Theory]
    [InlineData("no candidate", 0)]
    [InlineData("candidate", 1)]
    public void OnlyABodyWithACandidateIsValidated(string shape, int validations)
    {
        var body = shape == "candidate"
            ? Case("stored by stloc").Body
            : Body([Matrix], code => code.Local(LoadArgument, 1).Return());
        var validator = new CountingValidator(Validator());

        new StructTemporaryFinder(new LocalUseReader(), new ControlFlowGraphBuilderFactory().Create(), validator).Find(body);

        Assert.Equal(validations, validator.Calls);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        Assert.Throws<ArgumentNullException>("uses", () => new StructTemporaryFinder(null!, graphs, Validator()));
        Assert.Throws<ArgumentNullException>("graphs", () => new StructTemporaryFinder(new LocalUseReader(), null!, Validator()));
        Assert.Throws<ArgumentNullException>("stacks", () => new StructTemporaryFinder(new LocalUseReader(), graphs, null!));
        Assert.Throws<ArgumentNullException>("body", () => Finder().Find(null!));
    }

    private static StructTemporaryFinder Finder() =>
        new(new LocalUseReader(), new ControlFlowGraphBuilderFactory().Create(), Validator());

    // static Matrix Run(Impl source, Matrix other, int flag): the code, with these locals.
    private static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Matrix, Impl, Matrix, StructViewBodies.Int32), 1);
        return new(method, 8, [.. locals.Select(static local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    private sealed class CountingValidator(ITypedStackValidator inner) : ITypedStackValidator
    {
        public int Calls { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Calls++;
            return inner.Validate(graph);
        }
    }
}
