// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A method whose every path reaches a BeforeFieldInit type's static fields with
// nothing observable on the way checks the type once, at its entry: one check
// covers every field of the type, and a body that already checks at its entry
// stays as it is. A static method or constructor of a precise type checks its
// own type at its entry whatever its paths, since invoking it initializes that
// type.
public sealed class BeforeFieldInitEntryInitializerTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly EntityKey OwnerKey = new(Assembly, 0x02000001);
    private static readonly EntityKey InitializerKey = new(Assembly, 0x06000001);
    private static readonly EntityKey FirstKey = new(Assembly, 0x04000001);
    private static readonly EntityKey SecondKey = new(Assembly, 0x04000002);
    private static readonly EntityKey OtherKey = new(Assembly, 0x02000003);
    private static readonly EntityKey OtherInitializerKey = new(Assembly, 0x06000004);
    private static readonly EntityKey OtherFieldKey = new(Assembly, 0x04000003);
    private static readonly EntityKey PlainKey = new(Assembly, 0x02000004);
    private static readonly EntityKey PlainFieldKey = new(Assembly, 0x04000004);
    private static readonly CilOperand First = new CilOperand.Entity(FirstKey);
    private static readonly CilOperand Other = new CilOperand.Entity(OtherFieldKey);

    [Fact]
    public void ChecksATypeOnceForAllOfItsFields()
    {
        var body = Body(
            I(0, CilOperation.LoadStaticField, new CilOperand.Entity(FirstKey)), I(1, CilOperation.Pop),
            I(2, CilOperation.LoadStaticField, new CilOperand.Entity(SecondKey)), I(3, CilOperation.Pop),
            I(4, CilOperation.Return));

        var rewritten = Initializer().Rewrite(body);

        Assert.Equal(
            [CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.LoadStaticField, CilOperation.Pop,
                CilOperation.LoadStaticField, CilOperation.Pop, CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Entity(FirstKey), rewritten.Instructions[0].Operand);
        Assert.Same(rewritten, Initializer().Rewrite(rewritten));
    }

    // The first access to First (offset 10) after a prefix; checked at the entry only where nothing before it on any
    // path could tell the initializer ran early.
    [Theory]
    [InlineData("locals and arithmetic", true)]
    [InlineData("each arm", true)]
    [InlineData("a plain type's field address", true)]
    [InlineData("a call", false)]
    [InlineData("a division", false)]
    [InlineData("a plain type's field", false)]
    [InlineData("an array length", false)]
    [InlineData("an arm that returns", false)]
    [InlineData("a loop", false)]
    [InlineData("another type first", false)]
    public void OnlyAFirstAccessNothingObservablePrecedesIsCheckedAtEntry(string prefix, bool checkedAtEntry)
    {
        CilInstruction[] before = prefix switch
        {
            "locals and arithmetic" => [Arg(), I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(3)), I(2, CilOperation.Add), I(3, CilOperation.StoreLocal, new CilOperand.Index(0))],
            "each arm" => [Arg(), I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(3)), I(2, CilOperation.Branch, new CilOperand.BranchTarget(10)), I(3, CilOperation.Nop)],
            "a plain type's field address" => [I(0, CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(PlainFieldKey)), I(1, CilOperation.Pop)],
            "a call" => [I(0, CilOperation.Call, new CilOperand.Entity(InitializerKey))],
            "a division" => [Arg(), Arg(1), I(2, CilOperation.Divide), I(3, CilOperation.Pop)],
            "a plain type's field" => [I(0, CilOperation.LoadStaticField, new CilOperand.Entity(PlainFieldKey)), I(1, CilOperation.Pop)],
            "an array length" => [I(0, CilOperation.LoadNull), I(1, CilOperation.LoadArrayLength), I(2, CilOperation.Pop)],
            "an arm that returns" => [Arg(), I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(10)), I(2, CilOperation.Return)],
            "a loop" => [Arg(), I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0))],
            "another type first" => [I(0, CilOperation.LoadStaticField, Other), I(1, CilOperation.Pop)],
            _ => throw new ArgumentOutOfRangeException(nameof(prefix)),
        };
        // The prefix's last instruction falls through to the access at 10.
        var body = Body([.. before[..^1], before[^1] with { NextOffset = 10 }, I(10, CilOperation.LoadStaticField, First),
            I(11, CilOperation.Pop), I(12, CilOperation.Return)]);

        var rewritten = Initializer().Rewrite(body);

        Assert.Equal(checkedAtEntry, rewritten.Instructions[0] is { Operation: CilOperation.LoadStaticFieldAddress } check && check.Operand == First);
        Assert.Equal(checkedAtEntry ? 1 : 0, rewritten.Instructions.Count(instruction => instruction.Operand == First) - 1);
        Assert.Same(rewritten, Initializer().Rewrite(rewritten));
    }

    // Checks move in the order they ran: the walk goes on past one type's accesses while each path reaches the next type
    // with nothing observable before it, and stops where paths reach different types first.
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void ChecksMoveInTheOrderTheyRan(bool sameOrder, int moved)
    {
        var body = Body(
            Arg(), I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(6)),
            I(2, CilOperation.LoadStaticFieldAddress, First), I(3, CilOperation.Pop),
            I(4, CilOperation.LoadStaticFieldAddress, Other), I(5, CilOperation.Branch, new CilOperand.BranchTarget(10)),
            I(6, CilOperation.LoadStaticFieldAddress, sameOrder ? First : Other), I(7, CilOperation.Pop),
            I(8, CilOperation.LoadStaticFieldAddress, sameOrder ? Other : First), I(9, CilOperation.Nop),
            I(10, CilOperation.Pop), I(11, CilOperation.Return));

        var rewritten = Initializer().Rewrite(body);

        Assert.Equal(
            new[] { First, Other }[..moved],
            rewritten.Instructions.Take(moved * 2).Where(instruction => instruction.Operation == CilOperation.LoadStaticFieldAddress)
                .Select(instruction => instruction.Operand));
        Assert.Equal(body.Instructions.Length + moved * 2, rewritten.Instructions.Length);
        Assert.Same(rewritten, Initializer().Rewrite(rewritten));
    }

    // call; br H; B: First; H: First; brtrue B; ret: every path from the loop's header reaches First first, so the block
    // that enters the loop checks it before its branch, once.
    [Fact]
    public void ALoopWhoseHeaderReadsTheTypeIsCheckedBeforeItsBranch()
    {
        var body = Body(
            I(0, CilOperation.Call, new CilOperand.Entity(InitializerKey)), I(1, CilOperation.Branch, new CilOperand.BranchTarget(4)),
            I(2, CilOperation.LoadStaticField, First), I(3, CilOperation.Pop),
            I(4, CilOperation.LoadStaticField, First), I(5, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(2)),
            I(6, CilOperation.Return));

        var rewritten = Initializer().Rewrite(body);

        Assert.Equal(
            [CilOperation.Call, CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.Branch,
                CilOperation.LoadStaticField, CilOperation.Pop, CilOperation.LoadStaticField, CilOperation.BranchIfTrue,
                CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(First, rewritten.Instructions[1].Operand);
        Assert.Equal(new CilOperand.BranchTarget(6), rewritten.Instructions[3].Operand);
        Assert.Equal(new CilOperand.BranchTarget(4), rewritten.Instructions[7].Operand);
        Assert.Same(rewritten, Initializer().Rewrite(rewritten));
    }

    // call; i = 0; br H; B: First; H: i < arg; blt B; ret: the header only tests, so the block that enters the loop runs a
    // copy of the test and checks First only when the loop runs, then branches to the header as before; a body with a
    // call before First, or a header with a call, keeps the check in the loop.
    [Theory]
    [InlineData("pure test", true)]
    [InlineData("call in the body", false)]
    [InlineData("call in the header", false)]
    public void ALoopThatRunsChecksTheTypeItsBodyReadsFirstOnce(string shape, bool placed)
    {
        var body = Body(
            I(0, CilOperation.Call, new CilOperand.Entity(InitializerKey)),
            I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            I(3, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            shape == "call in the body" ? I(4, CilOperation.Call, new CilOperand.Entity(InitializerKey)) : I(4, CilOperation.Nop),
            I(5, CilOperation.LoadStaticField, First), I(6, CilOperation.Pop),
            shape == "call in the header" ? I(7, CilOperation.Call, new CilOperand.Entity(InitializerKey)) : I(7, CilOperation.Nop),
            I(8, CilOperation.LoadLocal, new CilOperand.Index(0)), Arg(9),
            I(10, CilOperation.BranchIfLessThanSigned, new CilOperand.BranchTarget(4)),
            I(11, CilOperation.Return));

        var rewritten = Initializer().Rewrite(body);

        if (!placed)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal(
            [CilOperation.Call, CilOperation.LoadInt32, CilOperation.StoreLocal,
                CilOperation.Nop, CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.BranchIfLessThanSigned,
                CilOperation.Branch, CilOperation.LoadStaticFieldAddress, CilOperation.Pop, CilOperation.Branch,
                CilOperation.Nop, CilOperation.LoadStaticField, CilOperation.Pop,
                CilOperation.Nop, CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.BranchIfLessThanSigned,
                CilOperation.Return],
            rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(8), rewritten.Instructions[6].Operand);
        Assert.Equal(new CilOperand.BranchTarget(18), rewritten.Instructions[7].Operand);
        Assert.Equal(First, rewritten.Instructions[8].Operand);
        Assert.Equal(new CilOperand.BranchTarget(14), rewritten.Instructions[10].Operand);
        Assert.Equal(new CilOperand.BranchTarget(11), rewritten.Instructions[17].Operand);
        Assert.Same(rewritten, Initializer().Rewrite(rewritten));
    }

    // call; i = 0; br H; B: nop; First; pop; H: <header ending in its branch back to B>; ret. The entry runs a copy of a
    // header that reads only locals, arguments and constants and works only on what it pushes; a header that stores
    // (`while (i++ < n)`, which would then count twice), takes a value it did not push, leaves a value, or touches a
    // static field keeps the check in the loop. So does a loop whose test branches forward, or back into a body that lies
    // before the entry's branch, since the loop passes after this one read a loop from its entry branch to its test.
    [Theory]
    [InlineData("arithmetic", true)]
    [InlineData("a one-operand test", true)]
    [InlineData("a conversion", true)]
    [InlineData("a copy and a pop", true)]
    [InlineData("a null test", true)]
    [InlineData("a division", false)]
    [InlineData("a counter that increments", false)]
    [InlineData("an argument store", false)]
    [InlineData("more taken than pushed", false)]
    [InlineData("a value left", false)]
    [InlineData("a static field address", false)]
    [InlineData("a forward test", false)]
    [InlineData("a body before the entry", false)]
    public void TheEntryRunsACopyOnlyOfATestItCanRunTwice(string header, bool placed)
    {
        CilOperand Local() => new CilOperand.Index(0);
        (CilOperation, CilOperand?)[] test = header switch
        {
            "arithmetic" => [(CilOperation.LoadLocal, Local()), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                (CilOperation.Add, null), (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
            "a one-operand test" => [(CilOperation.LoadLocal, Local()), (CilOperation.BranchIfTrue, null)],
            "a conversion" => [(CilOperation.LoadLocal, Local()), (CilOperation.ConvertInt64, null),
                (CilOperation.ConvertInt32, null), (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
            "a copy and a pop" => [(CilOperation.Nop, null), (CilOperation.LoadLocal, Local()), (CilOperation.Duplicate, null),
                (CilOperation.Pop, null), (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
            "a counter that increments" => [(CilOperation.LoadLocal, Local()), (CilOperation.Duplicate, null),
                (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.Add, null), (CilOperation.StoreLocal, Local()),
                (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
            "an argument store" => [(CilOperation.LoadArgument, Local()), (CilOperation.StoreArgument, Local()),
                (CilOperation.LoadLocal, Local()), (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
            "more taken than pushed" => [(CilOperation.Pop, null), (CilOperation.LoadLocal, Local()), (CilOperation.LoadLocal, Local()),
                (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
            "a value left" => [(CilOperation.LoadLocal, Local()), (CilOperation.LoadLocal, Local()), (CilOperation.LoadArgument, Local()),
                (CilOperation.BranchIfLessThanSigned, null)],
            "a static field address" => [(CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(PlainFieldKey)),
                (CilOperation.Pop, null), (CilOperation.LoadLocal, Local()), (CilOperation.LoadArgument, Local()),
                (CilOperation.BranchIfLessThanSigned, null)],
            "a null test" => [(CilOperation.LoadLocal, Local()), (CilOperation.LoadNull, null), (CilOperation.BranchIfNotEqual, null)],
            "a division" => [(CilOperation.LoadLocal, Local()), (CilOperation.LoadArgument, Local()), (CilOperation.Divide, null),
                (CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), (CilOperation.BranchIfLessThanSigned, null)],
            _ => [(CilOperation.LoadLocal, Local()), (CilOperation.LoadArgument, Local()), (CilOperation.BranchIfLessThanSigned, null)],
        };
        List<CilInstruction> code = header == "a body before the entry"
            ?
            [
                // call; br P; B: nop; First; pop; br H; P: br H; H: <test back to B>; ret
                I(0, CilOperation.Call, new CilOperand.Entity(InitializerKey)), I(1, CilOperation.Branch, new CilOperand.BranchTarget(6)),
                I(2, CilOperation.Nop), I(3, CilOperation.LoadStaticField, First), I(4, CilOperation.Pop),
                I(5, CilOperation.Branch, new CilOperand.BranchTarget(7)), I(6, CilOperation.Branch, new CilOperand.BranchTarget(7)),
            ]
            :
            [
                I(0, CilOperation.Call, new CilOperand.Entity(InitializerKey)),
                I(1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
                I(3, CilOperation.Branch, new CilOperand.BranchTarget(7)),
                I(4, CilOperation.Nop), I(5, CilOperation.LoadStaticField, First), I(6, CilOperation.Pop),
            ];
        var into = header == "a body before the entry" ? 2 : 4;
        foreach (var (operation, operand) in test)
        {
            code.Add(I(code.Count, operation, operand ?? (operation >= CilOperation.BranchIfTrue
                ? new CilOperand.BranchTarget(header == "a forward test" ? code.Count + 2 : into)
                : new CilOperand.None())));
        }
        code.Add(I(code.Count, CilOperation.Return));
        if (header == "a forward test")
        {
            // H falls through to the exit, and its test branches forward to X: First; pop; br B, which closes the loop.
            code.AddRange([I(code.Count, CilOperation.LoadStaticField, First), I(code.Count + 1, CilOperation.Pop),
                I(code.Count + 2, CilOperation.Branch, new CilOperand.BranchTarget(into))]);
        }
        var body = Body([.. code]);

        var rewritten = Initializer().Rewrite(body);

        Assert.Equal(placed, !ReferenceEquals(body, rewritten));
        if (placed)
        {
            // The copy, its branch to the check, the branch out, the check, then the original branch to the header.
            var copy = test.Length;
            Assert.Equal([.. test.Select(static instruction => instruction.Item1), CilOperation.Branch, CilOperation.LoadStaticFieldAddress,
                    CilOperation.Pop, CilOperation.Branch],
                rewritten.Instructions.Skip(3).Take(copy + 4).Select(static instruction => instruction.Operation));
            Assert.Equal(First, rewritten.Instructions[3 + copy + 1].Operand);
            Assert.Same(rewritten, Initializer().Rewrite(rewritten));
        }
    }

    // if (input) return First; return 0; in a method of the fields' precise type, or of another type, or as an instance
    // method of their type.
    [Theory]
    [InlineData("own static", true)]
    [InlineData("own static, as an instance", true)]
    [InlineData("own constructor", true)]
    [InlineData("own instance", false)]
    [InlineData("other type", false)]
    public void APreciseTypesOwnStaticMethodChecksItAtEntry(string method, bool checkedAtEntry)
    {
        var declaring = method == "other type" ? new EntityKey(Assembly, 0x02000002) : OwnerKey;
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000003), declaring,
            method == "own constructor" ? ".ctor" : "Run", method is "own static" or "own static, as an instance" or "other type",
            MethodSignatureModel.Create(CliValueKind.I4, [CliValueKind.I4]), 1);
        var body = new CilMethodBody(
            definition,
            1, [],
            [
                I(0, CilOperation.LoadArgument, new CilOperand.Index(0)), I(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(4)),
                I(2, CilOperation.LoadStaticField, new CilOperand.Entity(FirstKey)), I(3, CilOperation.Return),
                I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(5, CilOperation.Return),
            ]);
        if (method == "own static, as an instance")
        {
            body = body with
            {
                MethodInstance = new(definition, CliTypeIdentity.Named(Assembly, "", "Owner", false), [], definition.Signature),
            };
        }

        var rewritten = Initializer(beforeFieldInit: false).Rewrite(body);

        Assert.Equal(checkedAtEntry, rewritten.Instructions[0].Operation == CilOperation.LoadStaticFieldAddress);
        if (checkedAtEntry)
        {
            Assert.Equal(CilOperation.Pop, rewritten.Instructions[1].Operation);
            Assert.Equal(6, ((CilOperand.BranchTarget)rewritten.Instructions[3].Operand).Offset);
        }
        else
        {
            Assert.Same(body, rewritten);
        }
    }

    // arg; pop; First; pop; ret moves its check to the entry, except with the rule off, in a method with exception
    // regions, and in a type initializer.
    [Theory]
    [InlineData("moved")]
    [InlineData("disabled")]
    [InlineData("exception regions")]
    [InlineData("type initializer")]
    public void SomeBodiesKeepTheirChecksWhereTheyAre(string body)
    {
        var plain = Body(Arg(), I(1, CilOperation.Pop), I(2, CilOperation.LoadStaticField, First), I(3, CilOperation.Pop),
            I(4, CilOperation.Return));
        var input = body switch
        {
            "exception regions" => plain with
            {
                ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 2, 2, 2, OwnerKey, null)],
            },
            "type initializer" => plain with { Method = plain.Method with { Name = ".cctor" } },
            _ => plain,
        };
        var program = new Program(beforeFieldInit: true);
        var initializer = new BeforeFieldInitEntryInitializer(new ControlFlowGraphBuilderFactory().Create(), program, program,
            program, enabled: body != "disabled");

        Assert.Equal(body == "moved", !ReferenceEquals(input, initializer.Rewrite(input)));
    }

    [Fact]
    public void ItNeedsEachCollaborator()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var program = new Program(beforeFieldInit: true);
        Assert.Equal("graphs", Assert.Throws<ArgumentNullException>(() => new BeforeFieldInitEntryInitializer(null!, program, program, program, true)).ParamName);
        Assert.Equal("types", Assert.Throws<ArgumentNullException>(() => new BeforeFieldInitEntryInitializer(graphs, null!, program, program, true)).ParamName);
        Assert.Equal("methods", Assert.Throws<ArgumentNullException>(() => new BeforeFieldInitEntryInitializer(graphs, program, null!, program, true)).ParamName);
        Assert.Equal("fields", Assert.Throws<ArgumentNullException>(() => new BeforeFieldInitEntryInitializer(graphs, program, program, null!, true)).ParamName);
        Assert.Throws<ArgumentNullException>(() => Initializer().Rewrite(null!));
    }

    private static BeforeFieldInitEntryInitializer Initializer(bool beforeFieldInit = true)
    {
        var program = new Program(beforeFieldInit);
        return new(new ControlFlowGraphBuilderFactory().Create(), program, program, program, enabled: true);
    }

    private static CilInstruction Arg(int offset = 0) => I(offset, CilOperation.LoadArgument, new CilOperand.Index(0));

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, [CliValueKind.I4]), 1), 2, [CliValueKind.I4], [.. instructions]);

    // Cache (First, Second) and Other (OtherField) have initializers, Plain (PlainField) has none; every other type is
    // Cache. Other is always BeforeFieldInit.
    private sealed class Program(bool beforeFieldInit = true) : ITypeRepository, IMethodRepository, IFieldRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            key == OtherKey ? new(OtherKey, "Fixture", "Other", false, [OtherFieldKey], [OtherInitializerKey]) { IsBeforeFieldInit = true } :
            key == PlainKey ? new(PlainKey, "Fixture", "Plain", false, [PlainFieldKey], []) { IsBeforeFieldInit = true } :
            new(OwnerKey, "Fixture", "Cache", false, [FirstKey, SecondKey], [InitializerKey]) { IsBeforeFieldInit = beforeFieldInit };

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, key == OtherInitializerKey ? OtherKey : OwnerKey, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, key == OtherFieldKey ? OtherKey : key == PlainFieldKey ? PlainKey : OwnerKey,
                key == FirstKey ? "First" : key == SecondKey ? "Second" : "Field", CliValueKind.I4, true)
            {
                SignatureType = CliTypeIdentity.Primitive("i4", CliValueKind.I4),
            };
    }
}
