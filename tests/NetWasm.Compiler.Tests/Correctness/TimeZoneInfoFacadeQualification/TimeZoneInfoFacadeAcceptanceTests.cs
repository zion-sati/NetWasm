// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness.TimeZoneInfoFacadeQualification;

public sealed class TimeZoneInfoFacadeAcceptanceTests
{
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void LocalSemanticsMatchDesktop(
        string profileName,
        WasmTarget target)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var compiler = services.GetRequiredService<IRoslynCorpusCompiler>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var netWasm = new TimeZoneInfoFacadeExecutionHarness(environment, processes);
        var profile = Enum.Parse<CilProfile>(profileName);
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            var fixture = TimeZoneInfoFacadeCorpus.CreateLocalSemantics(environment);
            var compilation = compiler.Compile(fixture, profile, directory);
            using var asset = TimeZoneInfoFacadeAssetConfiguration.FromEnvironment();
            var execution = netWasm.Run(compilation, target, asset);

            foreach (var observation in execution.Observations)
            {
                Assert.True(
                    observation.Value.Kind == OracleObservationKind.Value,
                    $"input={observation.Key}, kind={observation.Value.Kind}, " +
                    $"exception={observation.Value.ExceptionType}");
            }
            // Desktop .NET 11's answers (InvariantGlobalization) for the zones the qualification runs in.
            int[] expected = asset.TimeZone switch
            {
                "Australia/Melbourne" => [-1301, 1401, 1501, 1601, 1701, 1801, 1901, -2001, 2101, 2201, -2303],
                "America/New_York" => [-1301, 1401, 1501, -1601, 1701, 1801, -1901, -2001, 2101, -2202, -2301],
                _ => throw new InvalidOperationException(
                    $"No desktop answers are recorded for TZ='{asset.TimeZone}'."),
            };
            Assert.Equal(
                expected,
                Enumerable.Range(0, expected.Length).Select(index => execution.Observations[index].Value ?? int.MinValue));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void PublicFacadeMatchesDesktopOracleAcrossProfilesAndTargets(
        string profileName,
        WasmTarget target)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var compiler = services.GetRequiredService<IRoslynCorpusCompiler>();
        var desktop = services.GetRequiredService<IDesktopOracleRunner>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var netWasm = new TimeZoneInfoFacadeExecutionHarness(environment, processes);
        var profile = Enum.Parse<CilProfile>(profileName);
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            var fixture = TimeZoneInfoFacadeCorpus.Create(environment);
            var compilation = compiler.Compile(fixture, profile, directory);
            var expected = desktop.Run(compilation, TestContext.Current.CancellationToken);
            using var asset = TimeZoneInfoFacadeAssetConfiguration.FromEnvironment();
            var execution = netWasm.Run(compilation, target, asset);

            Assert.Equal(target, execution.Target);
            Assert.Equal(expected.Keys.Order(), execution.Observations.Keys.Order());
            foreach (var input in expected.Keys)
            {
                var actual = execution.Observations[input];
                Assert.True(actual.Kind == OracleObservationKind.Value,
                    $"input {input}: {actual.Kind} {actual.ExceptionType} {actual.Detail}");
                Assert.Equal(expected[input].Value, actual.Value);
                Assert.Null(actual.ExceptionType);
            }
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    // TZ names a zone, and the asset is absent or cannot be read: as desktop .NET does when it cannot read TZ's zone,
    // local time is UTC. These bypass the desktop oracle, which reads the host's own time zone data; the parity tests
    // compare a TZ naming no zone of the data with desktop.
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void MissingAssetMakesLocalTimeUtcAcrossProfilesAndTargets(
        string profileName,
        WasmTarget target) =>
        AssertLocalTimeUtc(profileName, target, TimeZoneInfoFacadeCorpus.CreateMissingAsset, corruptAsset: false);

    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void CorruptAssetMakesLocalTimeUtcAcrossProfilesAndTargets(
        string profileName,
        WasmTarget target) =>
        AssertLocalTimeUtc(profileName, target, TimeZoneInfoFacadeCorpus.CreateCorruptAsset, corruptAsset: true);

    // No asset deployed, whatever TZ names: other zones are not found, the only system zone is UTC, and UTC's aliases
    // are UTC under their own ids, as on desktop .NET.
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm64, "Australia/Melbourne")]
    [InlineData("Release", WasmTarget.Wasm32, "Australia/Melbourne")]
    [InlineData("Debug", WasmTarget.Wasm64, "UTC")]
    [InlineData("Release", WasmTarget.Wasm32, "UTC")]
    public void LookupsWithoutTheAssetFindOnlyUtc(string profileName, WasmTarget target, string timeZone)
    {
        using var asset = TimeZoneInfoFacadeAssetConfiguration.Missing(timeZone);
        var observations = RunWithoutAsset(profileName, target, asset, [0, 1, 2, 3, 4]);
        AssertObserved(observations[0], OracleObservationKind.Value, value: 0);
        AssertObserved(observations[1], OracleObservationKind.ManagedException,
            exceptionType: "System.TimeZoneNotFoundException");
        AssertObserved(observations[2], OracleObservationKind.Value, value: 1);
        AssertObserved(observations[3], OracleObservationKind.Value, value: 1);
        AssertObserved(observations[4], OracleObservationKind.Value, value: 1);
    }

    // An asset that cannot be read: its zones are invalid, as desktop .NET's corrupt zoneinfo files are; the system
    // zones are UTC alone, and UTC's aliases need no data.
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    public void LookupsInACorruptAssetAreInvalid(string profileName, WasmTarget target)
    {
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            using var asset = TimeZoneInfoFacadeAssetConfiguration.Corrupt(
                ResolveAssetPath(),
                directory,
                "Australia/Melbourne");
            var observations = RunWithoutAsset(profileName, target, asset, [0, 1, 2, 3, 4]);
            AssertObserved(observations[0], OracleObservationKind.Value, value: 0);
            AssertObserved(observations[1], OracleObservationKind.ManagedException,
                exceptionType: "System.InvalidTimeZoneException");
            AssertObserved(observations[2], OracleObservationKind.Value, value: 1);
            AssertObserved(observations[3], OracleObservationKind.Value, value: 1);
            AssertObserved(observations[4], OracleObservationKind.Value, value: 1);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    // A mismatch reports the whole observation, the exception's detail included.
    private static void AssertObserved(
        OracleObservation observation,
        OracleObservationKind kind,
        int? value = null,
        string? exceptionType = null) =>
        Assert.True(
            observation.Kind == kind &&
            (value == null || observation.Value == value) &&
            (exceptionType == null || observation.ExceptionType == exceptionType),
            $"expected {kind} {value} {exceptionType}; observed {observation}");

    private static ImmutableDictionary<int, OracleObservation> RunWithoutAsset(
        string profileName,
        WasmTarget target,
        TimeZoneInfoFacadeAssetConfiguration asset,
        ImmutableArray<int> inputs)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var compiler = services.GetRequiredService<IRoslynCorpusCompiler>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var netWasm = new TimeZoneInfoFacadeExecutionHarness(environment, processes);
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            var compilation = compiler.Compile(
                TimeZoneInfoFacadeCorpus.CreateWithoutAsset(environment, inputs),
                Enum.Parse<CilProfile>(profileName),
                directory);
            var execution = netWasm.Run(compilation, target, asset);
            Assert.Equal(inputs.Order(), execution.Observations.Keys.Order());
            return execution.Observations;
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static void AssertLocalTimeUtc(
        string profileName,
        WasmTarget target,
        Func<CompilerCorrectnessEnvironment, CorpusFixture> createFixture,
        bool corruptAsset)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var compiler = services.GetRequiredService<IRoslynCorpusCompiler>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var netWasm = new TimeZoneInfoFacadeExecutionHarness(environment, processes);
        var profile = Enum.Parse<CilProfile>(profileName);
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            using var asset = corruptAsset
                ? TimeZoneInfoFacadeAssetConfiguration.Corrupt(
                    ResolveAssetPath(),
                    directory,
                    "Australia/Melbourne")
                : TimeZoneInfoFacadeAssetConfiguration.Missing("Australia/Melbourne");
            var compilation = compiler.Compile(
                createFixture(environment),
                profile,
                directory);
            var execution = netWasm.Run(compilation, target, asset);
            AssertObserved(Assert.Single(execution.Observations.Values), OracleObservationKind.Value, value: 0);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static string ResolveAssetPath() =>
        Environment.GetEnvironmentVariable("NETWASM_TIMEZONE_ASSET_PATH")
        ?? throw new InvalidOperationException(
            "NETWASM_TIMEZONE_ASSET_PATH must name the selected timezone asset.");
}
