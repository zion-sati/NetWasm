// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.Tests.Units;

using static EarlyCutoffFixtures;

// The compile report's line on whether the edited methods kept their contributions.
public sealed class ContributionReportWriterTests
{
    private readonly ContributionReportWriter _writer = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var inputs = Inputs(10);
        var changes = new CompilationInputComparer(new AssemblyInputComparer()).Compare(inputs, inputs);

        Assert.Throws<ArgumentNullException>(() => _writer.Describe(null!, inputs, changes));
        Assert.Throws<ArgumentNullException>(() => _writer.Describe(inputs, null!, changes));
        Assert.Throws<ArgumentNullException>(() => _writer.Describe(inputs, inputs, null!));
    }

    [Fact]
    public void NoEditedMethodsHaveNothingToCompare()
    {
        var inputs = Inputs(10, contribution: 5);

        Assert.Equal("contributions: no edited methods to compare\n",
            _writer.Describe(inputs, inputs, new CompilationInputComparer(new AssemblyInputComparer()).Compare(inputs, inputs)));
    }

    [Fact]
    public void AnEditWithNoRecordedContributionsHasNothingToCompare()
    {
        var before = Inputs(10);
        var after = Inputs(11, contribution: 5);

        Assert.Equal("contributions: no edited methods to compare\n",
            _writer.Describe(before, after, new CompilationInputComparer(new AssemblyInputComparer()).Compare(before, after)));
    }

    [Fact]
    public void AnEditThatKeepsItsContributionsIsAllKept()
    {
        var before = Inputs(10, contribution: 5);
        var after = Inputs(11, contribution: 5);

        Assert.Equal("contributions: 1 kept, 0 changed\n",
            _writer.Describe(before, after, new CompilationInputComparer(new AssemblyInputComparer()).Compare(before, after)));
    }

    [Fact]
    public void TheAccountNamesEachEditedInstanceThatChangedOrWentAway()
    {
        var before = new CompilationInputs([new("App", new(1, 1), new(Shape, Bodies(10)))])
        {
            Contributions = new Dictionary<string, MethodContributionRecord>
            {
                ["Kept"] = Record(0x06000001, 1),
                ["Changed"] = Record(0x06000001, 2),
                ["Gone"] = Record(0x06000001, 3),
            }.ToFrozenDictionary(),
        };
        var after = new CompilationInputs([new("App", new(2, 2), new(Shape, Bodies(11)))])
        {
            Contributions = new Dictionary<string, MethodContributionRecord>
            {
                ["Kept"] = Record(0x06000001, 1),
                ["Changed"] = Record(0x06000001, 9),
                ["New"] = Record(0x06000001, 4),
                ["Unedited"] = Record(0x06000002, 5),
            }.ToFrozenDictionary(),
        };

        var account = _writer.Describe(before, after, new CompilationInputComparer(new AssemblyInputComparer()).Compare(before, after));

        Assert.StartsWith("contributions: 1 kept, 3 changed: ", account, StringComparison.Ordinal);
        Assert.Contains("Gone (no longer analyzed)", account, StringComparison.Ordinal);
        Assert.Contains("Changed", account, StringComparison.Ordinal);
        Assert.EndsWith("\n", account, StringComparison.Ordinal);
    }
}
