// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class CompilerRuntimeFeatureListerTests
{
    private readonly CompilerRuntimeFeatureLister _lister = new();

    [Fact]
    public void RejectsAMissingCompilation() => Assert.Throws<ArgumentNullException>(() => _lister.List(null!));

    [Fact]
    public void UnsetFeaturesListNone() => Assert.Empty(_lister.List(CliTestData.Compilation()));

    [Fact]
    public void FeaturesAreOrderedByOrdinalName() =>
        Assert.Equal(["B", "a", "b"], _lister.List(CliTestData.Compilation(runtimeFeatures: ["b", "a", "B"])));
}
