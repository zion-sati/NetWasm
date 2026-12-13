// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness.TimeZoneInfoFacadeQualification;

// TimeZoneInfo's public behavior against desktop .NET over the same time zone data: desktop reads the selected asset's
// entries as its zoneinfo directory (TZDIR), in invariant globalization mode as NetWasm carries no globalization data,
// and both run in TZ's zone. Each input is one area of the parity fixture, answered as a hash of the area's text.
public sealed class TimeZoneInfoDesktopParityTests
{
    // The fixture's answer for an area that threw outside its own checks, as a missing zone makes both sides do.
    private const int AreaFailed = int.MinValue;

    // The fixture's EntryPoint.EchoBase: input 1000 + area writes the area's text.
    private const int EchoBase = 1000;

    [Theory]
    [InlineData("Release", WasmTarget.Wasm32)]
    [InlineData("Debug", WasmTarget.Wasm64)]
    public void PublicBehaviorMatchesDesktopOverTheSameZones(
        string profileName,
        WasmTarget target) =>
        AssertMatchesDesktop(profileName, target, timeZone: null);

    // TZ naming no zone of the data (missing, a directory), empty, or prefixed by ':': desktop's local zone is then
    // UTC (or TZ's zone without the ':'), and every other area still answers as it does.
    [Theory]
    [InlineData("Pacific/Not_A_Zone")]
    [InlineData("America")]
    [InlineData("")]
    [InlineData(":Australia/Melbourne")]
    public void LocalTimeMatchesDesktopWhenTzNamesNoZone(string timeZone) =>
        AssertMatchesDesktop("Release", WasmTarget.Wasm32, timeZone);

    private static void AssertMatchesDesktop(string profileName, WasmTarget target, string? timeZone)
    {
        using var services = CorrectnessTestAssets.CreateServices();
        var environment = services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var compiler = services.GetRequiredService<IRoslynCorpusCompiler>();
        var processes = services.GetRequiredService<IQualifiedProcessRunner>();
        var progress = services.GetRequiredService<IDesktopOracleProgressReporter>();
        var directory = CorrectnessTestAssets.CreateDirectory();
        try
        {
            using var asset = TimeZoneInfoFacadeAssetConfiguration.FromEnvironment(timeZone);
            var zoneinfo = Path.Combine(directory, "zoneinfo");
            TimeZoneAssetDirectory.Extract(asset.AssetPath!, zoneinfo);
            var desktop = new DesktopOracleRunner(
                environment,
                new EnvironmentProcessRunner(processes, ImmutableDictionary.CreateRange(
                [
                    KeyValuePair.Create("TZ", asset.TimeZone),
                    KeyValuePair.Create("TZDIR", zoneinfo),
                    KeyValuePair.Create("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "1"),
                ])),
                progress);
            // Desktop takes a zone's standard offset from its transitions up to now, so NetWasm reads the host's clock.
            var netWasm = new TimeZoneInfoFacadeExecutionHarness(
                environment,
                new EnvironmentProcessRunner(
                    processes,
                    ImmutableDictionary<string, string>.Empty.Add("NETWASM_ORACLE_SYSTEM_CLOCK", "host")));
            var fixture = TimeZoneInfoFacadeCorpus.CreateParity(environment);
            var compilation = compiler.Compile(fixture, Enum.Parse<CilProfile>(profileName), directory);
            var expected = desktop.Run(compilation, TestContext.Current.CancellationToken);
            var actual = netWasm.Run(compilation, target, asset);

            var problems = new List<string>();
            foreach (var area in fixture.Inputs)
            {
                if (!Answered(expected[area]) || !Answered(actual.Observations[area]))
                {
                    problems.Add(
                        $"area {area} did not answer (desktop: {expected[area]}; NetWasm: {actual.Observations[area]})");
                    continue;
                }
                if (expected[area].Value != actual.Observations[area].Value)
                {
                    problems.Add($"area {area} differs from desktop");
                }
            }
            if (problems.Count != 0)
            {
                // NetWasm's text of each area that threw ends with the exception and its stack. Desktop's batch oracle
                // answers on stdout, so its text comes from running the fixture's input 1000 + area under the same
                // TZ and TZDIR.
                var failed = fixture.Inputs.Where(area => !Answered(actual.Observations[area])).ToImmutableArray();
                var text = "";
                if (!failed.IsEmpty)
                {
                    var echo = compiler.Compile(
                        TimeZoneInfoFacadeCorpus.CreateParity(environment, [.. failed.Select(area => EchoBase + area)]),
                        Enum.Parse<CilProfile>(profileName),
                        Directory.CreateDirectory(Path.Combine(directory, "echo")).FullName);
                    text = netWasm.Run(echo, target, asset).StandardOutput;
                }
                Assert.Fail(string.Join("; ", problems) + ". Both sides' observations and NetWasm's output: " +
                    WriteFailureLog(profileName, target, fixture, expected, actual, text) +
                    "\nNetWasm's text of the areas that threw:\n" + text);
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

    private static bool Answered(OracleObservation observation) =>
        observation.Kind == OracleObservationKind.Value && observation.Value != AreaFailed;

    // Every observation of both sides (a failed area's output holds its exception and stack) and NetWasm's whole
    // output, kept past the test's directory.
    private static string WriteFailureLog(
        string profileName,
        WasmTarget target,
        CorpusFixture fixture,
        ImmutableDictionary<int, OracleObservation> expected,
        TimeZoneInfoFacadeExecution actual,
        string failedAreasText)
    {
        var path = Path.Combine(Path.GetTempPath(), $"timezone-parity-{profileName}-{target}-{Guid.NewGuid():N}.log");
        var log = new StringBuilder();
        foreach (var area in fixture.Inputs)
        {
            log.Append("area ").Append(area).Append('\n')
                .Append("desktop: ").Append(expected[area]).Append('\n')
                .Append("NetWasm: ").Append(actual.Observations[area]).Append('\n');
        }
        log.Append("NetWasm output:\n").Append(actual.StandardOutput).Append('\n')
            .Append("NetWasm's text of the areas that threw:\n").Append(failedAreasText).Append('\n');
        File.WriteAllText(path, log.ToString());
        return path;
    }
}
