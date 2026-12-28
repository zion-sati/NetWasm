// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class StructFieldUseReaderTests
{
    private static readonly MethodInstanceModel Two = Method(2, addresses: 2);

    private static readonly ReversePostorderPlacer Order = new();

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void EachUseOfAnAddressIsRead(string shape)
    {
        var (write, expected) = Cases[shape];

        var uses = Uses.Read(Body(write), CilOperation.LoadLocalAddress, Locals);

        Assert.Equal(expected, string.Join(", ", uses.OrderBy(static use => use.Instruction).ThenBy(static use => use.Argument).Select(static use =>
            $"{use.Kind} {use.Variable} {Render(use.Path)} at {use.Instruction}" +
            (use.Callee is null ? "" : $" by {use.Callee.Definition.Name}:{use.Argument}"))));
    }

    [Fact]
    public void AnArgumentsAddressIsReadTheSameWay()
    {
        var method = Method(3);

        var uses = Uses.Read(BodyOf(method, static code => code.Argument(0).Read(Count).Drop().Return()), CilOperation.LoadArgument,
            new Dictionary<int, CliTypeIdentity> { [0] = BuilderType });

        Assert.Equal((StructFieldUseKind.Read, 0, 1), (uses.Single().Kind, uses.Single().Variable, uses.Single().Instruction));
    }

    // The decider is asked with the type of the part the address reaches, and which of the instruction's operands it is.
    [Fact]
    public void AnAccessThatReachesPastItsPartKeepsTheAddress()
    {
        var parts = new Nothing();
        var reader = new StructFieldUseReader(Graphs, new StackEffectResolver(new Calls()), new Calls(), new AccessedFieldReader(Fields), parts, Order);

        var uses = reader.Read(Body(static code => code.Of(1).Of(0).Inner(Segment).Call(Two).Int(0).Return()), CilOperation.LoadLocalAddress, Locals);

        Assert.Equal("Kept 0 segment at 3, Kept 1 all at 3",
            string.Join(", ", uses.OrderBy(static use => use.Variable)
                .Select(static use => $"{use.Kind} {use.Variable} {Render(use.Path)} at {use.Instruction}")));
        Assert.Equal(["Call 0 Fixture.Builder", "Call 1 Fixture.Segment", "LoadFieldAddress 0 Fixture.Builder"], parts.Asked.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (effects, calls) = (new StackEffectResolver(new Calls()), new Calls());

        var fields = new AccessedFieldReader(Fields);

        Assert.Throws<ArgumentNullException>(() => new StructFieldUseReader(null!, effects, calls, fields, new Parts(), Order));
        Assert.Throws<ArgumentNullException>(() => new StructFieldUseReader(Graphs, null!, calls, fields, new Parts(), Order));
        Assert.Throws<ArgumentNullException>(() => new StructFieldUseReader(Graphs, effects, null!, fields, new Parts(), Order));
        Assert.Throws<ArgumentNullException>(() => new StructFieldUseReader(Graphs, effects, calls, null!, new Parts(), Order));
        Assert.Throws<ArgumentNullException>(() => new StructFieldUseReader(Graphs, effects, calls, fields, null!, Order));
        Assert.Throws<ArgumentNullException>(() => new StructFieldUseReader(Graphs, effects, calls, fields, new Parts(), null!));
        Assert.Throws<ArgumentNullException>(() => Uses.Read(null!, CilOperation.LoadLocalAddress, new Dictionary<int, CliTypeIdentity>()));
        Assert.Throws<ArgumentNullException>(() => Uses.Read(Body(static code => code.Int(0).Return()), CilOperation.LoadLocalAddress, null!));
    }

    private static readonly CliTypeIdentity BuilderType = ((CilOperand.TypeIdentity)StructType).Value;

    private static readonly Dictionary<int, CliTypeIdentity> Locals = new() { [0] = BuilderType, [1] = BuilderType };

    // Follows an address inward and says that every other access reaches past its part.
    private sealed class Nothing : IPartAccessDecider
    {
        internal List<string> Asked { get; } = [];

        public bool StaysWithin(CilInstruction instruction, int operand, CliTypeIdentity part)
        {
            Asked.Add($"{instruction.Operation} {operand} {part.FullName}");
            return instruction.Operation == CilOperation.LoadFieldAddress;
        }
    }

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["a field read"] = (static code => code.Of(0).Read(Count).Return(), "Read 0 count at 1"),
        ["an inner field read"] = (static code => code.Of(0).Inner(Segment).Read(Length).Return(), "Read 0 segment.length at 2"),
        ["the struct read"] = (static code => code.Of(1).Op(CilOperation.LoadObject, StructType).Drop().Int(0).Return(), "Read 1 all at 1"),
        ["a field written"] = (static code => code.Of(0).Int(3).Write(Count).Int(0).Return(), "Written 0 count at 2"),
        ["the struct cleared"] = (static code => code.Of(0).Op(CilOperation.InitializeObject, StructType).Int(0).Return(), "Written 0 all at 1"),
        ["the struct stored"] = (static code => code.Of(0).Get(1).Op(CilOperation.StoreObject, StructType).Int(0).Return(), "Written 0 all at 2"),
        ["one struct copied to another"] = (static code => code.Of(0).Of(1).Op(CilOperation.CopyObject, StructType).Int(0).Return(),
            "Written 0 all at 2, Read 1 all at 2"),
        ["addresses passed"] = (static code => code.Of(1).Inner(Segment).Of(0).Call(Two).Int(0).Return(),
            "Passed 1 segment at 3 by M2:0, Passed 0 all at 3 by M2:1"),
        ["an address stored"] = (static code => code.Of(0).Set(3).Int(0).Return(), "Kept 0 all at 1"),
        ["an address dropped"] = (static code => code.Of(0).Drop().Int(0).Return(), ""),
        ["an address duplicated"] = (static code => code.Of(0).Op(CilOperation.Duplicate).Read(Count).Write(Count).Int(0).Return(),
            "Read 0 count at 2, Written 0 count at 3"),
        ["an address carried into the next block"] = (static code => code.Of(0).Argument(0).Branch(CilOperation.BranchIfTrue, "other")
            .Read(Count).Return().Label("other").Read(Wide).Drop().Int(0).Return(), "Read 0 count at 3, Read 0 wide at 5"),
        ["an address where two paths join"] = (static code => code.Of(0).Argument(0).Branch(CilOperation.BranchIfTrue, "join")
            .Op(CilOperation.Nop).Label("join").Read(Count).Return(), "Read 0 count at 4"),
        ["an address under what each path leaves"] = (static code => code.Of(0).Argument(0).Branch(CilOperation.BranchIfTrue, "other")
            .Int(1).Branch(CilOperation.Branch, "join").Label("other").Int(2).Label("join").Write(Count).Int(0).Return(), "Written 0 count at 6"),
        ["another address on each path"] = (static code => code.Argument(0).Branch(CilOperation.BranchIfTrue, "other")
            .Of(0).Branch(CilOperation.Branch, "join").Label("other").Of(1).Label("join").Read(Count).Return(), "Kept 0 all at 3, Kept 1 all at 4"),
        ["an address only the first path leaves"] = (static code => code.Argument(0).Branch(CilOperation.BranchIfTrue, "other")
            .Of(0).Branch(CilOperation.Branch, "join").Label("other").Branch(CilOperation.Leave, "join").Label("join").Int(0).Return(), "Kept 0 all at 3"),
        ["an address only the last path leaves"] = (static code => code.Argument(0).Branch(CilOperation.BranchIfTrue, "other")
            .Branch(CilOperation.Leave, "join").Label("other").Of(0).Label("join").Int(0).Return(), "Kept 0 all at 3"),
        ["an address around a loop"] = (static code => code.Of(0).Label("loop").Argument(0).Branch(CilOperation.BranchIfTrue, "loop")
            .Read(Count).Return(), "Kept 0 all at 0"),
        ["an address left on the way back"] = (static code => code.Argument(0).Label("loop").Drop().Of(0).Argument(0)
            .Branch(CilOperation.BranchIfTrue, "loop").Read(Count).Return(), "Kept 0 all at 4, Read 0 count at 5"),
        ["another local"] = (static code => code.Of(4).Read(Low).Return(), ""),
    };
}
