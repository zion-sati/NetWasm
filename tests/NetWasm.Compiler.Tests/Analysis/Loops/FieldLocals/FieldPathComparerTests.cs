// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.FieldLocals;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class FieldPathComparerTests
{
    public static TheoryData<string> Pairs() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Pairs))]
    public void PathsAreComparedByTheirFields(string pair)
    {
        var (left, right, expected) = Cases[pair];

        Assert.Equal(expected, new FieldPathComparer(Fields).Compare(left, right).ToString());
        Assert.Equal(expected, new FieldPathComparer(Fields).Compare(right, left).ToString());
    }

    [Fact]
    public void RejectsAMissingRepository() => Assert.Throws<ArgumentNullException>(() => new FieldPathComparer(null!));

    private static readonly Dictionary<string, (FieldPath Left, FieldPath Right, string Expected)> Cases = new()
    {
        ["one field"] = (Path(Segment, Start), Path(Segment, Start), "Same"),
        ["the whole struct twice"] = (Path(), Path(), "Same"),
        ["a field and the struct"] = (Path(Count), Path(), "Overlapping"),
        ["a field and one inside it"] = (Path(Segment), Path(Segment, Length), "Overlapping"),
        ["two fields"] = (Path(Count), Path(Wide), "Apart"),
        ["two fields of an inner struct"] = (Path(Segment, Start), Path(Segment, Length), "Apart"),
        ["a field and one inside another"] = (Path(Count), Path(Segment, Start), "Apart"),
        ["fields that place themselves"] = (Path(Low), Path(High), "Overlapping"),
        ["fields of two types"] = (Path(Count), Path(Start), "Overlapping"),
    };
}
