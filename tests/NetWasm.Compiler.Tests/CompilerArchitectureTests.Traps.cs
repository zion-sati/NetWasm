// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

public sealed partial class CompilerArchitectureTests
{
    private static readonly Regex TrapAssumption = new(
        @"--ignore-implicit-traps|--traps-never-happen|(?<![\w-])-(?:tnh|iit)(?![\w-])|BINARYEN_IGNORE_IMPLICIT_TRAPS",
        RegexOptions.CultureInvariant);

    private static readonly string[] BuildTextExtensions =
        [".cs", ".json", ".targets", ".props", ".mjs", ".js", ".sh", ".py", ".rsp", ".txt"];

    private static readonly string[] BuildSourceDirectories = ["src", "eng"];

    // The byref null-check planner proves an address non-null from an access that reached one near it, which holds only
    // while every load and store that may trap stays in the module: nothing that builds or optimizes a module may tell
    // Binaryen (or emcc) to assume traps away.
    [Fact]
    public void NoBuildStepAssumesTrapsAway()
    {
        var root = TestAssets.FindRepositoryRoot();
        var violations = BuildSourceDirectories
            .SelectMany(directory => Directory.EnumerateFiles(Path.Combine(root, directory), "*", SearchOption.AllDirectories))
            .Where(path => BuildTextExtensions.Contains(Path.GetExtension(path), StringComparer.Ordinal))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => TrapAssumption.IsMatch(File.ReadAllText(path)))
            .Select(path => Path.GetRelativePath(root, path))
            .ToArray();

        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }
}
