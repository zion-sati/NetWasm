// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.TypeSwitches;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// What a method adds to the program, a kind at a time.
public sealed class MethodContributionItemReaderTests
{
    private readonly Strings _strings = new();
    private readonly Writes _writes = new();
    private readonly TypeFields _typeFields = new();

    [Fact]
    public void EachKindIsGivenOnceWhateverTheMethodAdds()
    {
        var kinds = Read(MethodAnalysis()).Select(static given => given.Kind).ToArray();

        Assert.Equal(kinds.Distinct(), kinds);
        Assert.Equal(21, kinds.Length);
    }

    // Each fact is an item of some kind, so a method that adds it is told from one that does not.
    [Fact]
    public void EachFactIsAnItem()
    {
        var plain = Items(MethodAnalysis());
        Assert.All(TypeSwitchGroupFactNamerTests.EachFact(), facts =>
            Assert.NotEqual(plain, Items(MethodAnalysis() with { Instructions = facts })));
    }

    [Fact]
    public void GivesTheStringsAndTheWrittenFieldsItIsTold()
    {
        _strings.Found = ["text"];
        _writes.Found = [1];
        var field = new CilOperand.Entity(new(Assembly, 0x04000001));
        var method = Method("Fixture.Owner", "Store", 1);
        var analysis = MethodAnalysis() with
        {
            Body = Managed(method, new CilMethodBody(method.Definition, 1, [], [Instruction(0, CilOperation.LoadNull, new CilOperand.None()), Instruction(1, CilOperation.StoreStaticField, field), Instruction(2, CilOperation.Return, new CilOperand.None())])),
        };

        var items = Items(analysis);

        Assert.Contains("5:text", items);
        Assert.Contains($"19:{field.Key}", items);
    }

    [Fact]
    public void GivesTheTypesThatTheFieldsOfTypeTypeStartWith()
    {
        _typeFields.Found = ["field=type"];

        Assert.Contains("24:field=type", Items(MethodAnalysis()));
    }

    // The types are the same for an array with lower bounds and one without.
    [Theory]
    [InlineData(CilOperation.NewRectangularArray, false)]
    [InlineData(CilOperation.NewBoundedRectangularArray, true)]
    public void AnArrayWithLowerBoundsIsAnItem(CilOperation operation, bool given)
    {
        var array = new CilOperand.TypeIdentity(CliTypeIdentity.Array(CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4), 2));
        var method = Method("Fixture.Owner", "Make", 1);
        var analysis = MethodAnalysis() with
        {
            Body = Managed(method, new CilMethodBody(method.Definition, 1, [], [Instruction(0, operation, array), Instruction(1, CilOperation.Return, new CilOperand.None())])),
        };

        Assert.Equal(given, Items(analysis).Contains($"22:{nameof(CilOperation.NewBoundedRectangularArray)}"));
    }

    [Fact]
    public void RejectsWhatItNeedsAndIsNotGiven()
    {
        var reader = new MethodContributionItemReader(_strings, _writes, _typeFields);

        Assert.Equal("analysis", Assert.Throws<ArgumentNullException>(() => reader.Read(null!, (_, _) => { })).ParamName);
        Assert.Equal("give", Assert.Throws<ArgumentNullException>(() => reader.Read(MethodAnalysis(), null!)).ParamName);
        Assert.Equal("strings", Assert.Throws<ArgumentNullException>(() => new MethodContributionItemReader(null!, _writes, _typeFields)).ParamName);
        Assert.Equal("fieldWrites", Assert.Throws<ArgumentNullException>(() => new MethodContributionItemReader(_strings, null!, _typeFields)).ParamName);
        Assert.Equal("typeFields", Assert.Throws<ArgumentNullException>(() => new MethodContributionItemReader(_strings, _writes, null!)).ParamName);
    }

    private string[] Items(ReachableMethodAnalysis analysis) =>
        [.. Read(analysis).SelectMany(static given => given.Items.Select(item => $"{given.Kind}:{item}"))];

    private List<(int Kind, string[] Items)> Read(ReachableMethodAnalysis analysis)
    {
        var given = new List<(int, string[])>();
        new MethodContributionItemReader(_strings, _writes, _typeFields).Read(analysis, (kind, items) => given.Add((kind, [.. items])));
        return given;
    }

    private sealed class Strings : IContributedStringReader
    {
        internal string[] Found { get; set; } = [];

        public IEnumerable<string> Read(ReachableMethodAnalysis analysis) => [.. analysis.Instructions.Strings, .. Found];
    }

    private sealed class TypeFields : ITypeFieldInitializerReader
    {
        internal string[] Found { get; set; } = [];

        public IEnumerable<string> Read(ReachableMethodAnalysis analysis) => Found;
    }

    private sealed class Writes : IFieldWriteFinder
    {
        internal int[] Found { get; set; } = [];

        public IReadOnlyList<int> Find(CilMethodBody body) => Found;
    }
}
