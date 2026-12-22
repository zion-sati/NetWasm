// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.RvaSpans.RvaSpanFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

// A definition keeps its local only while every read of it is a load of its value or a load of one of the span's own
// fields from its address, over a fake of the field reader.
public sealed class RvaSpanUseFinderTests
{
    private static readonly IReadOnlySet<int> NoEntries = new HashSet<int>();

    private readonly Fields _fields = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var body = Body(code => code.AssignSpan().Return());
        var definitions = new Dictionary<int, RvaSpanDefinition>();

        Assert.Throws<ArgumentNullException>(() => new RvaSpanUseFinder(null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, NoEntries, definitions));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, null!, definitions));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(body, NoEntries, null!));
    }

    [Fact]
    public void ALoadOfTheLocalsValueIsAUse()
    {
        var body = Body(code => code.AssignSpan().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return());

        var found = Finder().Find(body, NoEntries, Definitions(0));

        Assert.Equal([2], found.Uses[0]);
        Assert.Equal(new RvaSpanDefinition(0, 1, Data), found.Definitions[0]);
        Assert.Empty(_fields.Asked);
    }

    [Fact]
    public void ALoadOfTheLocalsAddressIsAUseWhenTheFieldReaderNamesTheNextInstruction()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());
        _fields.Answers[3] = "_length";

        var found = Finder().Find(body, NoEntries, Definitions(0));

        Assert.Equal([2], found.Uses[0]);
        Assert.Equal([3], _fields.Asked);
    }

    [Fact]
    public void ALoadOfTheLocalsAddressNoFieldFollowsRulesTheDefinitionOut()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());

        var found = Finder().Find(body, NoEntries, Definitions(0));

        Assert.Empty(found.Definitions);
        Assert.Empty(found.Uses);
    }

    [Fact]
    public void AnAddressWhoseNextInstructionIsAnEntryRulesTheDefinitionOutWithoutAskingTheReader()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());
        _fields.Answers[3] = "_length";

        var found = Finder().Find(body, new HashSet<int> { 3 }, Definitions(0));

        Assert.Empty(found.Definitions);
        Assert.Empty(_fields.Asked);
    }

    [Fact]
    public void ADisqualifyingReadDropsTheEarlierAndTheLaterUsesToo()
    {
        var body = Body(code => code.AssignSpan().Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop).Return());

        var found = Finder().Find(body, NoEntries, Definitions(0));

        Assert.Empty(found.Definitions);
        Assert.Empty(found.Uses);
    }

    [Fact]
    public void OnlyTheLocalsOfDefinitionsAreRead()
    {
        var body = Body(code => code.AssignSpan().Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Return(), Span, Span);

        var found = Finder().Find(body, NoEntries, Definitions(0));

        Assert.Empty(found.Uses[0]);
        Assert.Single(found.Definitions);
    }

    [Fact]
    public void EachLocalKeepsItsOwnUsesAndOneRuledOutLeavesTheOther()
    {
        var body = Body(code => code.AssignSpan(0).AssignSpan(1)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 1).Op(CilOperation.Pop).Return(), Span, Span);

        var found = Finder().Find(body, NoEntries, Definitions(0, 1));

        Assert.Equal([1], found.Definitions.Keys);
        Assert.Equal([4, 8], found.Uses[1]);
        Assert.Equal([1], found.Uses.Keys);
    }

    [Fact]
    public void TheGivenDefinitionsAreNotChanged()
    {
        var body = Body(code => code.AssignSpan().ReadSpanLength().Return());
        var definitions = Definitions(0);

        Finder().Find(body, NoEntries, definitions);

        Assert.Single(definitions);
    }

    private RvaSpanUseFinder Finder() => new(_fields);

    private static Dictionary<int, RvaSpanDefinition> Definitions(params int[] locals) =>
        locals.ToDictionary(local => local, local => new RvaSpanDefinition(local * 2, local * 2 + 1, Data));

    private sealed class Fields : IRvaSpanFieldReader
    {
        public Dictionary<int, string> Answers { get; } = [];

        public List<int> Asked { get; } = [];

        public string? Read(CilInstruction instruction, CilOperand.ReadOnlySpanData view)
        {
            Asked.Add(instruction.Offset);
            return Answers.GetValueOrDefault(instruction.Offset);
        }
    }
}
