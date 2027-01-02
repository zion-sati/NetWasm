// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Tests.Snapshots;

public sealed class WasmFunctionExportFinderTests
{
    private readonly WasmFunctionExportFinder _finder = new();

    [Theory]
    [InlineData("first", true)]
    [InlineData("second", true)]
    [InlineData("secon", false)]
    // The memory's name is not a function's.
    [InlineData("cm32p2_memory", false)]
    public void FindsAFunctionByItsExactName(string name, bool found) =>
        Assert.Equal(found, _finder.Finds(SnapshotModules.Module(
            SnapshotModules.Section(SnapshotModules.TypeSection, 0), SnapshotModules.Exports("first", "second")), name));

    [Fact]
    public void AModuleWithoutExportsHasNone() =>
        Assert.False(_finder.Finds(SnapshotModules.Module(SnapshotModules.Section(SnapshotModules.TypeSection, 0)), "first"));

    [Fact]
    public void RejectsATruncatedModuleAndMissingArguments()
    {
        Assert.Throws<CompilerException>(() => _finder.Finds(SnapshotModules.Module([SnapshotModules.ExportSection, 9, 1]), "first"));
        Assert.Throws<ArgumentNullException>(() => _finder.Finds(null!, "first"));
        Assert.Throws<ArgumentException>(() => _finder.Finds(SnapshotModules.Module(), " "));
    }
}
