// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

public sealed class WholeSpanFieldFinderTests
{
    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    // The loop reads each path once: the reads the finder found are those of the names in the case's list.
    [Theory]
    [MemberData(nameof(Shapes))]
    public void ASpansFieldsGoToLocalsTogether(string shape)
    {
        var (write, found, expected) = Cases[shape];
        var (method, loop) = Last(Body(code => code.Loop(2, write).Int(0).Return()));
        var fields = method.Uses.SelectMany(static at => at.Value)
            .Where(use => use.Kind == StructFieldUseKind.Read && found.Contains(Name(use.Variable, use.Path)))
            .Select(static use => new LoopField(use.Variable, use.Path, CliTypeIdentity.Primitive("i4", CliValueKind.I4), [use.Instruction], [], []))
            .OrderBy(static field => field.Reads[0]).ToImmutableArray();

        var kept = new WholeSpanFieldFinder(new Found(fields), Paths, Fields, Fields).Find(method, loop);

        Assert.Equal(expected, string.Join(", ", kept.Select(static field => Name(field.Variable, field.Path))));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var finder = new Found([]);

        Assert.Throws<ArgumentNullException>(() => new WholeSpanFieldFinder(null!, Paths, Fields, Fields));
        Assert.Throws<ArgumentNullException>(() => new WholeSpanFieldFinder(finder, null!, Fields, Fields));
        Assert.Throws<ArgumentNullException>(() => new WholeSpanFieldFinder(finder, Paths, null!, Fields));
        Assert.Throws<ArgumentNullException>(() => new WholeSpanFieldFinder(finder, Paths, Fields, null!));
    }

    private static string Name(int variable, FieldPath path) => $"{variable}.{Render(path)}";

    private static CilBuilder Values(CilBuilder code, int local) => code.Of(local).Inner(FieldLocalsKit.Values);

    private static CilBuilder ReadExtent(CilBuilder code) => Values(code, 0).Read(Extent).Drop();

    private static CilBuilder ReadBoth(CilBuilder code) => Values(ReadExtent(code), 0).Read(First).Drop();

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string[] Found, string Expected)> Cases = new()
    {
        ["both"] = (ReadBoth, ["0.values.extent", "0.values.first"], "0.values.extent, 0.values.first"),
        ["the length alone, with the reference read from memory"] = (ReadBoth, ["0.values.extent"], ""),
        ["the reference alone, with the length read from memory"] = (ReadBoth, ["0.values.first"], ""),
        ["the length alone, with nothing else read"] = (ReadExtent, ["0.values.extent"], "0.values.extent"),
        ["two of three"] = (static code => Values(ReadBoth(code), 0).Read(FieldLocalsKit.Version).Drop(), ["0.values.extent", "0.values.first"], ""),
        ["the length, with the whole span read"] = (static code => ReadExtent(code).Of(0).Read(FieldLocalsKit.Values).Drop(), ["0.values.extent"],
            "0.values.extent"),
        ["the length, with the span written"] = (static code => ReadExtent(code).Of(0).Get(1).Op(CilOperation.StoreObject, StructType),
            ["0.values.extent"], "0.values.extent"),
        ["one local's length, with another's reference in memory"] = (static code => Values(ReadExtent(code), 1).Read(First).Drop(),
            ["0.values.extent"], "0.values.extent"),
        ["a field next to the span, whose length stays in memory"] = (static code => ReadBoth(code).Of(0).Read(Count).Drop(),
            ["0.values.extent", "0.count"], "0.count"),
        ["fields of a struct without a reference"] = (static code => code.Of(0).Inner(Segment).Read(Start).Drop().Of(0).Inner(Segment).Read(Length).Drop(),
            ["0.segment.start"], "0.segment.start"),
        ["nothing"] = (ReadBoth, [], ""),
    };

    private sealed class Found(ImmutableArray<LoopField> fields) : ILoopFieldFinder
    {
        public ImmutableArray<LoopField> Find(LoopFieldMethod method, RoslynLoop loop) => fields;
    }
}
