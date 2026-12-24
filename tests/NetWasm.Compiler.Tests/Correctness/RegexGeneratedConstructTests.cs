// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

// One pattern for each construct .NET 11's regex generator, the one NetWasm.App.Ref carries, writes code for.
public sealed class RegexGeneratedConstructTests
{
    // Each pattern's value is what the generated regex reports, already equal to the interpreter's for the same pattern
    // on either runtime, or -1; so a wrong runner and a wrong interpreter both show.
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void EveryGeneratedConstructMatchesTheInterpreterAndDotNet(
        string profileName,
        WasmTarget target) => RegexSourceGenerationAcceptanceTests.AssertExecutes(
            profileName,
            target,
            SourceGenerationFixtureBuild.CreateRegexContracts);

    [Fact]
    public void EveryContractPatternHasAGeneratedRunnerAndAgreesOnDotNet()
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        using var built = SourceGenerationFixtureBuild.CreateRegexContracts(environment, processes, CilProfile.Release);
        var observations = services.GetRequiredService<IDesktopOracleRunner>()
            .Run(built.Compilation, TestContext.Current.CancellationToken);

        Assert.Equal(43, RegexSourceGenerationAcceptanceTests.CountOccurrences(
            built.GeneratedText, "private sealed class RunnerFactory"));
        Assert.DoesNotContain("could not be generated", built.GeneratedText, StringComparison.Ordinal);
        Assert.All(observations, static observation => Assert.True(observation.Value.Value >= 0, $"input {observation.Key}"));
    }
}
