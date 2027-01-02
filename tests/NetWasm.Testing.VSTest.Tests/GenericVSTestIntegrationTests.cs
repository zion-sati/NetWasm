// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Globalization;
using System.Xml.Linq;
using NetWasm.Hosting.Execution;
using NetWasm.Testing.VSTest.Tests.Adapter;
using NetWasm.Testing.VSTest.Tests.ProcessProbe;

namespace NetWasm.Testing.VSTest.Tests;

public sealed class GenericVSTestIntegrationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task StockVSTestReportsTheProgramsOutcome(int programExitCode)
    {
        using var fixture = GenericVSTestFixture.Create(programExitCode);
        var startInfo = new ProcessStartInfo
        {
            FileName = DotnetPath(),
            WorkingDirectory = fixture.Root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("vstest");
        startInfo.ArgumentList.Add(fixture.SourcePath);
        startInfo.ArgumentList.Add("/Framework:NetWasm,Version=v0.1");
        startInfo.ArgumentList.Add(
            $"/TestAdapterPath:{fixture.ExtensionRoot};{fixture.AdapterPath}");
        startInfo.ArgumentList.Add(
            "/TestAdapterLoadingStrategy:Explicit,DefaultRuntimeProviders,ExtensionsDirectory");
        startInfo.ArgumentList.Add($"/ResultsDirectory:{fixture.ResultsRoot}");
        startInfo.ArgumentList.Add("/Logger:trx;LogFileName=result.trx");
        startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en-US";

        using var process = new Process { StartInfo = startInfo };
        Assert.True(process.Start());
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        try
        {
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(cancellation.Token);
            await Task.WhenAll(output, error);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
        }

        var passes = programExitCode == 0;
        Assert.Equal(passes ? 0 : 1, process.ExitCode);
        var elements = XDocument.Load(fixture.ResultPath).Descendants().ToArray();
        Assert.Contains("The program ran.", elements.Single(element => element.Name.LocalName == "StdOut").Value, StringComparison.Ordinal);
        Assert.Equal(
            passes ? [] : [$"The program ended with exit code {programExitCode}."],
            elements.Where(element => element.Name.LocalName == "Message").Select(element => element.Value));
        var counters = elements.Single(element => element.Name.LocalName == "Counters");
        Assert.Equal("1", counters.Attribute("total")!.Value);
        Assert.Equal(passes ? "1" : "0", counters.Attribute("passed")!.Value);
        Assert.Equal(passes ? "0" : "1", counters.Attribute("failed")!.Value);
    }

    private static string DotnetPath() => NetWasm.TestInfrastructure.DotNetHost.Executable;
}

internal sealed class GenericVSTestFixture : IDisposable
{
    private GenericVSTestFixture(string root)
    {
        Root = root;
        ExtensionRoot = Path.Combine(root, "extensions");
        ResultsRoot = Path.Combine(root, "results");
        SourcePath = Path.Combine(root, "Example.Tests.dll");
        ResultPath = Path.Combine(ResultsRoot, "result.trx");
        ProviderPath = Path.Combine(
            ExtensionRoot,
            Path.GetFileName(typeof(NetWasmTestRuntimeProvider).Assembly.Location));
        AdapterPath = Path.Combine(
            ExtensionRoot,
            Path.GetFileName(typeof(SyntheticNetWasmTestDiscoverer).Assembly.Location));
    }

    internal string Root { get; }

    internal string ExtensionRoot { get; }

    internal string ResultsRoot { get; }

    internal string SourcePath { get; }

    internal string ResultPath { get; }

    internal string ProviderPath { get; }

    internal string AdapterPath { get; }

    internal static GenericVSTestFixture Create(int programExitCode)
    {
        var fixture = new GenericVSTestFixture(Path.Combine(
            Path.GetTempPath(),
            $"netwasm-generic-vstest-{Guid.NewGuid():N}"));
        Directory.CreateDirectory(fixture.ExtensionRoot);
        Directory.CreateDirectory(fixture.ResultsRoot);
        File.WriteAllText(fixture.SourcePath, string.Empty);
        fixture.WriteProgram(programExitCode);
        // Stock VSTest from the .NET 10 SDK, as a consumer's global.json selects it.
        // VSTest 18.11 in the .NET 11 RC3 SDK does not load runtime providers from
        // /TestAdapterPath, so it cannot run this source.
        File.WriteAllText(
            Path.Combine(fixture.Root, "global.json"),
            $$"""{ "sdk": { "version": "{{Sdk10MinimumVersion()}}", "rollForward": "latestFeature" } }""");

        var providerRoot = Path.GetDirectoryName(typeof(NetWasmTestRuntimeProvider).Assembly.Location)!;
        File.Copy(typeof(NetWasmTestRuntimeProvider).Assembly.Location, fixture.ProviderPath);
        File.Copy(typeof(SyntheticNetWasmTestDiscoverer).Assembly.Location, fixture.AdapterPath);
        // The bridge's package has the client beside the provider.
        var client = typeof(NetWasmArtifactClient).Assembly.Location;
        File.Copy(client, Path.Combine(fixture.ExtensionRoot, Path.GetFileName(client)));
        CopyDirectory(
            Path.Combine(providerRoot, "testhost"),
            Path.Combine(fixture.ExtensionRoot, "testhost"));
        return fixture;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    // What a build writes beside a test project's assembly, with the probe as the program's host.
    private void WriteProgram(int exitCode)
    {
        var fingerprint = new string('a', 64);
        var manifest = new string('b', 64);
        File.WriteAllBytes(
            Path.ChangeExtension(SourcePath, ".netwasm.execution.json"),
            new ExecutionDescriptorWriter(new ExecutionDescriptorValidator()).Write(new(
                1, fingerprint, Path.Combine(Root, "deployment.json"), manifest, "1.0.0",
                NetWasm.TestInfrastructure.DotNetHost.Executable, typeof(ProbeMarker).Assembly.Location)));
        File.WriteAllBytes(
            Path.ChangeExtension(SourcePath, ".netwasm.request.json"),
            new NetWasmExecutionRequestWriter(new NetWasmExecutionRequestValidator()).Write(new(
                1, fingerprint, manifest, [exitCode.ToString(CultureInfo.InvariantCulture)], [],
                new([], [], NetWasmNetworkPolicy.DenyAll, [], false), [])));
    }

    private static string Sdk10MinimumVersion()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "eng", "csharp15-toolchain.json")))
        {
            directory = directory.Parent ?? throw new InvalidOperationException(
                "The repository's eng/csharp15-toolchain.json was not found.");
        }
        using var toolchain = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
            Path.Combine(directory.FullName, "eng", "csharp15-toolchain.json")));
        return toolchain.RootElement.GetProperty("sdk10MinimumVersion").GetString()!;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }
        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }
}
