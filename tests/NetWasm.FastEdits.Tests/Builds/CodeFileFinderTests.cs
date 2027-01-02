// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Builds;

namespace NetWasm.FastEdits.Tests.Builds;

public sealed class CodeFileFinderTests
{
    [Fact]
    public void FindsWhatIsBesideEachAssembly()
    {
        using var folder = new TestFolder();
        foreach (var file in new[] { "one/Analyzer.dll", "one/Library.dll", "one/readme.txt", "other/Other.dll", "csc/csc.dll", "csc/de/csc.resources.dll", "sdk/Microsoft.Build.Framework.dll", "sdk/System.Memory.dll", "sdk/NuGet.targets" }) folder.Write(file, "");
        string At(string name) => Path.Combine(folder.Root, name);

        var found = new CodeFileFinder().Find([At("one/Analyzer.dll"), At("one/Library.dll")], At("csc"), At("sdk"));

        Assert.Equal(["csc/csc.dll", "one/Analyzer.dll", "one/Library.dll", "sdk/Microsoft.Build.Framework.dll", "sdk/System.Memory.dll"],
            found.Select(path => Path.GetRelativePath(folder.Root, path).Replace('\\', '/')).Order(StringComparer.Ordinal));
        Assert.Throws<ArgumentNullException>("assemblies", () => new CodeFileFinder().Find(null!, "a", "b"));
        Assert.Throws<ArgumentException>("compilerFolder", () => new CodeFileFinder().Find([], "", "b"));
        Assert.Throws<ArgumentException>("buildFolder", () => new CodeFileFinder().Find([], "a", ""));
    }
}
