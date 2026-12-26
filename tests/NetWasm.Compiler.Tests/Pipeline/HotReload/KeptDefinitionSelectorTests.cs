// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class KeptDefinitionSelectorTests
{
    private static readonly CompilerOptions HotReload = EmissionFixtures.Options with { HotReloadAssemblies = ["App"] };
    private static readonly LastCompilationInputs Last = new("units", CompilationInputs.Empty);

    [Fact]
    public void AnEditKeepsTheLastCompilesDefinitions() => Assert.NotNull(new KeptDefinitionSelector().Select(HotReload, Last));

    [Fact]
    public void AnotherCompileHasItsImages()
    {
        var replaced = new CallReplacement(new("App", Guid.NewGuid(), 0x06000001), 0, new("App", Guid.NewGuid(), 0x06000002));

        Assert.Null(new KeptDefinitionSelector().Select(HotReload, null));
        Assert.Null(new KeptDefinitionSelector().Select(EmissionFixtures.Options, Last));
        Assert.Null(new KeptDefinitionSelector().Select(HotReload with { VerifyCompiledUnits = true }, Last));
        Assert.Null(new KeptDefinitionSelector().Select(HotReload with { CallReplacements = [replaced] }, Last));
    }

    [Fact]
    public void NeedsOptions() => Assert.Throws<ArgumentNullException>("options", () => new KeptDefinitionSelector().Select(null!, Last));
}
