// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

public sealed class CompilerArgumentReaderTests
{
    private static readonly string Folder = Path.GetTempPath();

    [Fact]
    public void ReadsWhatABuildGives()
    {
        var read = new CompilerArgumentReader().Read(["/debug:portable", "/define:A;B", "/out:\"bin/My App.dll\"", "\"My File.cs\""], Folder);

        Assert.Equal("My App.dll", read.OutputFileName);
        Assert.Equal(Path.Combine(Folder, "My File.cs"), Assert.Single(read.SourceFiles).Path);
        Assert.Equal(["A", "B"], read.ParseOptions.PreprocessorSymbolNames);
    }

    [Theory]
    [InlineData("CS2007", "/debug:portable", "/out:a.dll", "/unknown", "a.cs")]
    [InlineData("name no output file", "/debug:portable", "/target:exe", "a.cs")]
    [InlineData("DebugType", "/out:a.dll", "a.cs")]
    [InlineData("DebugType", "/debug:embedded", "/out:a.dll", "a.cs")]
    [InlineData("listed twice", "/debug:portable", "/out:a.dll", "a.cs", "b.cs", "A.cs")]
    public void LeavesTheRestToABuild(string reason, params string[] arguments)
    {
        var refusal = Assert.Throws<BuildNeededException>(() => new CompilerArgumentReader().Read(arguments, Folder));

        Assert.Contains(reason, refusal.Message, StringComparison.Ordinal);
    }
}
