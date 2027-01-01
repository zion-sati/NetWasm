// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Analysis;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class ExactTypeTestRewriterTests
{
    private const string Library = "NetWasm.CoreLib";
    private static readonly CliTypeIdentity s_row = BarebonesFixtures.Class("Row");

    private readonly World _world = new();

    public ExactTypeTestRewriterTests() => _world.Define("NetWasm.ExactType", 0, "Is", "IsNot", "Receiver", "MaybeIs", "MaybeIsNot");

    [Theory]
    [InlineData("op_Equality", "Is")]
    [InlineData("op_Inequality", "IsNot")]
    public void AComparisonWithTypeofAsksTheLibrary(string comparison, string test)
    {
        var body = Body(Call("GetType", CilOperation.CallVirtual), Token(1), Call("GetTypeFromHandle"), Call(comparison));

        var read = Rewriter().Rewrite(body);

        Assert.Equal([CilOperation.Nop, CilOperation.LoadTypeToken, CilOperation.Nop, CilOperation.Call, CilOperation.Return],
            read.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(body.Instructions[1], read.Instructions[1]);
        Assert.Equal(body.Instructions.Select(static instruction => instruction.Offset), read.Instructions.Select(static instruction => instruction.Offset));
        Assert.Equal(test, Assert.IsType<CilOperand.MethodInstance>(read.Instructions[3].Operand).Value.Definition.Name);
    }

    // `x?.GetType() == typeof(T)`: a null comes to typeof beside the type of a value that is there.
    [Theory]
    [InlineData("op_Equality", "MaybeIs")]
    [InlineData("op_Inequality", "MaybeIsNot")]
    public void ANullThatJoinsTheComparisonIsAskedOfTheLibraryToo(string comparison, string test)
    {
        var body = Joined(6, Call("GetTypeFromHandle"), Call(comparison));

        var read = Rewriter().Rewrite(body);

        Assert.Equal(body.Instructions[..5], read.Instructions[..5]);
        Assert.Equal([CilOperation.Call, CilOperation.LoadTypeToken, CilOperation.Nop, CilOperation.Call, CilOperation.Return],
            read.Instructions[5..].Select(static instruction => instruction.Operation));
        Assert.Equal("Receiver", Assert.IsType<CilOperand.MethodInstance>(read.Instructions[5].Operand).Value.Definition.Name);
        Assert.Equal(test, Assert.IsType<CilOperand.MethodInstance>(read.Instructions[8].Operand).Value.Definition.Name);
    }

    // Any other value that joins it may be a Type object, or one that the comparison takes in another place.
    [Fact]
    public void AComparisonThatAnythingElseJoinsStays()
    {
        var comparison = new[] { Call("GetTypeFromHandle"), Call("op_Equality") };
        var joined = Joined(6, comparison);
        CilMethodBody[] bodies =
        [
            With(joined, 2, new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(0))),
            With(joined, 3, new(0, 1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6))),
            With(joined, 1, new(0, 1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3))),
            Joined(7, comparison),
            Joined(8, comparison),
            Body([.. new CilInstruction[] { new(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(2)), Call("GetType"), Token(1) }, .. comparison]),
        ];

        foreach (var body in bodies) Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A method that the metadata names by its key is found there.
    [Fact]
    public void AMethodIsReadFromItsKeyToo()
    {
        var getType = Definition("GetType", Library);
        _world.Declare(getType);
        var body = Body(new(0, 1, CilOperation.Call, new CilOperand.Entity(getType.Key)), Token(1), Call("GetTypeFromHandle"), Call("op_Equality"));

        Assert.NotSame(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void AnythingElseStays()
    {
        CilMethodBody[] bodies =
        [
            Body(Call("GetType"), Token(1), Call("GetTypeFromHandle"), Call("Equals")),
            Body(Call("GetType"), Token(1), Call("Other"), Call("op_Equality")),
            Body(Call("Other"), Token(1), Call("GetTypeFromHandle"), Call("op_Equality")),
            Body(Call("GetType", library: "App"), Token(1), Call("GetTypeFromHandle"), Call("op_Equality")),
            Body(Call("GetType"), Call("GetTypeFromHandle"), Call("op_Equality")),
            Body(new(0, 1, CilOperation.Call, new CilOperand.None()), Token(1), Call("GetTypeFromHandle"), Call("op_Equality")),
            Body(new(0, 1, CilOperation.LoadNull, new CilOperand.None()), Token(1), Call("GetTypeFromHandle"), Call("op_Equality")),
        ];

        foreach (var body in bodies) Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var (calls, landings) = (new LibraryCallReader(_world), new BranchLandingReader());

        Assert.Throws<ArgumentNullException>("types", () => new ExactTypeTestRewriter(null!, _world, calls, landings));
        Assert.Throws<ArgumentNullException>("methods", () => new ExactTypeTestRewriter(_world, null!, calls, landings));
        Assert.Throws<ArgumentNullException>("calls", () => new ExactTypeTestRewriter(_world, _world, null!, landings));
        Assert.Throws<ArgumentNullException>("landings", () => new ExactTypeTestRewriter(_world, _world, calls, null!));
        Assert.Throws<ArgumentNullException>("methods", () => new LibraryCallReader(null!));
        Assert.Throws<ArgumentNullException>("instruction", () => calls.MethodName(null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter().Rewrite(null!));
    }

    private ExactTypeTestRewriter Rewriter() => new(_world, _world, new LibraryCallReader(_world), new BranchLandingReader());

    // What C# writes for `x?.GetType()` before a comparison: a null and a branch to typeof, which is at 6.
    private static CilMethodBody Joined(int landing, params CilInstruction[] comparison) => Body(
        [new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(1)), new(0, 1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
            new(0, 1, CilOperation.LoadNull, new CilOperand.None()), new(0, 1, CilOperation.Branch, new CilOperand.BranchTarget(landing)),
            new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(1)), Call("GetType", CilOperation.CallVirtual), Token(1), .. comparison]);

    private static CilMethodBody With(CilMethodBody body, int index, CilInstruction instruction) => body with
    {
        Instructions = body.Instructions.SetItem(index, instruction with { Offset = index, NextOffset = index + 1 }),
    };

    private static CilInstruction Token(int offset) => new(offset, offset + 1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(s_row));

    private static CilInstruction Call(string name, CilOperation operation = CilOperation.Call, string library = Library) =>
        new(0, 1, operation, new CilOperand.MethodInstance(ValidationTestData.Instance() with { Definition = Definition(name, library) }));

    private static MethodDefinitionModel Definition(string name, string library) => ValidationTestData.Method() with
    {
        Key = new(new(library), 0x06000999),
        DeclaringType = new(new(library), 0x02000001),
        Name = name,
    };

    private static CilMethodBody Body(params CilInstruction[] instructions) => new(ValidationTestData.Method(), 2, [],
        [.. instructions.Append(new(0, 1, CilOperation.Return, new CilOperand.None()))
            .Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);
}
