// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;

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

    // Without an asset that can be read, whatever TZ names: other zones are not found (invalid, when the asset is there but
    // cannot be read, as desktop .NET's corrupt zoneinfo files are), the only system zone is UTC, and UTC's aliases are UTC
    // under their own ids, as on desktop .NET. Local time is UTC, as when desktop .NET cannot read TZ's zone. These bypass
    // the desktop oracle, which reads the host's own time zone data; the parity tests compare a TZ naming no zone of the
    // data with desktop. One compile serves every run, each of which is a process of its own.
    [Theory]
    [InlineData("Debug", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Release", WasmTarget.Wasm64)]
    public void OnlyUtcIsKnownWithoutAReadableAsset(string profileName, WasmTarget target)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var compiler = services.GetRequiredService<IRoslynCorpusCompiler>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var netWasm = new TimeZoneInfoFacadeExecutionHarness(environment, processes);
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            using var missing = TimeZoneInfoFacadeAssetConfiguration.Missing("Australia/Melbourne");
            using var missingInUtc = TimeZoneInfoFacadeAssetConfiguration.Missing("UTC");
            using var corrupt = TimeZoneInfoFacadeAssetConfiguration.Corrupt(
                ResolveAssetPath(),
                directory,
                "Australia/Melbourne");
            var compilation = compiler.Compile(
                TimeZoneInfoFacadeCorpus.CreateWithoutAsset(environment),
                Enum.Parse<CilProfile>(profileName),
                directory);
            ImmutableArray<int> lookups = [0, 1, 2, 3, 4];
            ImmutableArray<int> localTime = [5, 6];

            var executions = netWasm.Run(compilation, target,
            [
                new(missing, lookups), new(missingInUtc, lookups), new(corrupt, lookups),
                new(missing, localTime), new(missingInUtc, localTime), new(corrupt, localTime),
            ]);

            AssertLookups(executions[0], "System.TimeZoneNotFoundException");
            AssertLookups(executions[1], "System.TimeZoneNotFoundException");
            AssertLookups(executions[2], "System.InvalidTimeZoneException");
            foreach (var execution in executions[3..])
            {
                Assert.Equal(localTime.Order(), execution.Observations.Keys.Order());
                AssertObserved(execution.Observations[5], OracleObservationKind.Value, value: 0);
                AssertObserved(execution.Observations[6], OracleObservationKind.Value, value: 0);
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

    private static void AssertLookups(TimeZoneInfoFacadeExecution execution, string otherZoneException)
    {
        Assert.Equal(Enumerable.Range(0, 5), execution.Observations.Keys.Order());
        AssertObserved(execution.Observations[0], OracleObservationKind.Value, value: 0);
        AssertObserved(execution.Observations[1], OracleObservationKind.ManagedException,
            exceptionType: otherZoneException);
        AssertObserved(execution.Observations[2], OracleObservationKind.Value, value: 1);
        AssertObserved(execution.Observations[3], OracleObservationKind.Value, value: 1);
        AssertObserved(execution.Observations[4], OracleObservationKind.Value, value: 1);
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

    private static string ResolveAssetPath() =>
        Environment.GetEnvironmentVariable("NETWASM_TIMEZONE_ASSET_PATH")
        ?? throw new InvalidOperationException(
            "NETWASM_TIMEZONE_ASSET_PATH must name the selected timezone asset.");
}
