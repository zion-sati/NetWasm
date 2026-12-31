// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;

namespace NetWasm.Sdk.Tests;

// A library's NetWasmJavaScriptModule items reach the app through project references, transitively, each with its
// owner; the app declares the modules its host supplies, which bundle no file; a library cannot declare one.
public sealed class LibraryJavaScriptModuleFlowTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "netwasm-module-flow", Guid.NewGuid().ToString("N"));

    public LibraryJavaScriptModuleFlowTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // An MSBuild node may still hold a file; nothing here is kept.
        }
    }

    [Fact]
    public void ProjectReferencesFlowLibraryModulesTransitivelyWithTheirOwners()
    {
        Project("Lib", "Library", """<NetWasmJavaScriptModule Include="lib.mjs" Module="lib.module" />""",
            properties: "<PackageId>Example.Lib</PackageId>", files: ["lib.mjs"]);
        Project("Mid", "Library", """<NetWasmJavaScriptModule Include="mid.mjs" Module="mid.module" />""",
            references: ["Lib"], files: ["mid.mjs"]);
        Project("App", "JsModule", """<NetWasmJavaScriptModule Include="app.mjs" Module="app.module" />""",
            references: ["Mid"], files: ["app.mjs"]);

        var (exit, output) = Run("App", "ProbeModules");

        Assert.True(exit == 0, output);
        var modules = Lines(output, "__MODULE__");
        Assert.Contains($"app.module||{Path.Combine(_root, "App", "app.mjs")}", modules);
        Assert.Contains($"mid.module|Mid|{Path.Combine(_root, "Mid", "mid.mjs")}", modules);
        Assert.Contains($"lib.module|Example.Lib|{Path.Combine(_root, "Lib", "lib.mjs")}", modules);
        Assert.Equal(3, modules.Length);
    }

    [Fact]
    public void AHostSuppliedModuleBundlesNoFileAndNeedsNone()
    {
        Project("App", "JsModule", """
            <NetWasmJavaScriptModule Include="app.mjs" Module="app.module" />
            <NetWasmJavaScriptModule Include="analytics" HostSupplied="true" />
            """, files: ["app.mjs"]);

        var (validateExit, validate) = Run("App", "_NetWasmValidateJavaScriptItems");
        Assert.True(validateExit == 0, validate);
        Assert.DoesNotContain("NWSDK093", validate, StringComparison.Ordinal);

        var (exit, output) = Run("App", "ProbeModules");
        Assert.True(exit == 0, output);
        Assert.Equal([$"app.module||{Path.Combine(_root, "App", "app.mjs")}"], Lines(output, "__BUNDLED__"));
    }

    [Fact]
    public void ALibraryCannotDeclareWhatItsHostSupplies()
    {
        Project("Lib", "Library", """<NetWasmJavaScriptModule Include="analytics" HostSupplied="true" />""");

        var (exit, output) = Run("Lib", "_NetWasmMergeJavaScriptModules");

        Assert.NotEqual(0, exit);
        Assert.Contains("NWSDK110", output, StringComparison.Ordinal);
        Assert.Contains("'analytics' is HostSupplied", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AModuleNamedAfterAWasiInterfaceServesIt()
    {
        Project("App", "JsModule", """
            <NetWasmJavaScriptModule Include="app.mjs" Module="app.module" />
            <NetWasmJavaScriptModule Include="clock.mjs" Module="wasi:clocks/system-clock" />
            <NetWasmJavaScriptModule Include="wasi:random/random" HostSupplied="true" />
            """, files: ["app.mjs", "clock.mjs"]);

        var (exit, output) = Run("App", "ProbeModules");

        Assert.True(exit == 0, output);
        Assert.Equal([$"wasi:clocks/system-clock|{Path.Combine(_root, "App", "clock.mjs")}", "wasi:random/random|"], Lines(output, "__SERVED__"));
    }

    [Theory]
    [InlineData("Library")]
    [InlineData("Exe")]
    public void OnlyAGeneratedHostUsesTheAppsWasiModules(string outputType)
    {
        Project("App", outputType, """<NetWasmJavaScriptModule Include="clock.mjs" Module="wasi:clocks/system-clock" />""", files: ["clock.mjs"]);

        var (exit, output) = Run("App", "_NetWasmMergeJavaScriptModules");

        Assert.NotEqual(0, exit);
        Assert.Contains("NWSDK124", output, StringComparison.Ordinal);
        Assert.Contains("serve wasi:clocks/system-clock", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""<NetWasmJavaScriptModule Include="clock.mjs" Module="wasi:clocks/system-clock" />""", true)]
    [InlineData("""<NetWasmJavaScriptModule Include="wasi:clocks/system-clock" HostSupplied="true" />""", false)]
    public void AWorkerTakesItsWasiModulesFromFiles(string item, bool allowed)
    {
        Project("App", "JsModule", item, "<NetWasmJavaScriptHosts>page;worker</NetWasmJavaScriptHosts>", files: ["clock.mjs"]);

        var (exit, output) = Run("App", "_NetWasmMergeJavaScriptModules");

        Assert.Equal(allowed, exit == 0);
        Assert.Equal(!allowed, output.Contains("NWSDK131: The NetWasmJavaScriptModule item 'wasi:clocks/system-clock'", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""<NetWasmJavaScriptModule Include="clock.mjs" Module="wasi:clocks/system-clock" />""", true)]
    [InlineData("""<NetWasmJavaScriptModule Include="wasi:clocks/system-clock" HostSupplied="true" />""", true)]
    [InlineData("""<NetWasmJavaScriptModule Include="clock.mjs" Module="clock" />""", false)]
    public void AnAppThatServesWasiGetsItsTypes(string item, bool expected)
    {
        Project("App", "JsModule", item, "<NetWasmJavaScriptHosts>custom</NetWasmJavaScriptHosts>", files: ["clock.mjs"]);

        var (exit, output) = Run("App", "_NetWasmMergeJavaScriptModules");

        Assert.True(exit == 0, output);
        var types = new FileInfo(Path.Combine(_root, "App", "obj", "netwasm-wasi.d.ts"));
        Assert.Equal(expected, types.Exists);
        if (expected) Assert.Contains("declare module \"netwasm:wasi\"", File.ReadAllText(types.FullName), StringComparison.Ordinal);
    }

    // The host that the build writes has files of its own, which answer at once. A module that serves the app's files, and a
    // host that the build does not write, may answer later.
    [Theory]
    [InlineData("JsModule", "", "", true)]
    [InlineData("JsModule", "", "<NetWasmJavaScriptHosts>custom</NetWasmJavaScriptHosts>", true)]
    [InlineData("JsModule", """<NetWasmJavaScriptModule Include="own.mjs" Module="wasi:clocks/system-clock" />""", "", true)]
    [InlineData("JsModule", """<NetWasmJavaScriptModule Include="own.mjs" Module="wasi:filesystem/preopens" />""", "", false)]
    [InlineData("JsModule", """<NetWasmJavaScriptModule Include="own.mjs" Module="wasi:filesystem/types" />""", "", false)]
    [InlineData("JsModule", """<NetWasmJavaScriptModule Include="wasi:filesystem/preopens" HostSupplied="true" />""", "", false)]
    [InlineData("Exe", "", "<NetWasmRawWasm>true</NetWasmRawWasm><NetWasmPublishTarget>browser</NetWasmPublishTarget>", true)]
    [InlineData("Exe", "", "<NetWasmRawWasm>true</NetWasmRawWasm>", true)]
    [InlineData("Library", "", "<NetWasmRawWasm>true</NetWasmRawWasm>", false)]
    [InlineData("Exe", "", "", false)]
    [InlineData("Library", "", "", false)]
    public void OnlyTheHostsOwnFilesAnswerAtOnce(string outputType, string item, string properties, bool expected)
    {
        Project("App", outputType, item, properties, files: ["own.mjs"]);

        var (exit, output) = Run("App", "ProbeModules");

        Assert.True(exit == 0, output);
        Assert.Equal([expected ? "true" : "false"], Lines(output, "__AT_ONCE__"));
    }

    // The host that the build writes for an app takes console output with one call. A module that serves an output stream
    // gets it as a stream, and so does a command, which runs outside that host too.
    [Theory]
    [InlineData("JsModule", "", "", true)]
    [InlineData("JsModule", "", "<NetWasmJavaScriptHosts>custom</NetWasmJavaScriptHosts>", true)]
    [InlineData("JsModule", "", "<NetWasmJavaScriptHosts>page;worker;node</NetWasmJavaScriptHosts>", true)]
    [InlineData("JsModule", "<NetWasmJavaScriptModule Include=\"own.mjs\" Module=\"wasi:cli/stdin\" />", "", true)]
    [InlineData("JsModule", "<NetWasmJavaScriptModule Include=\"own.mjs\" Module=\"wasi:cli/stdout\" />", "", false)]
    [InlineData("JsModule", "<NetWasmJavaScriptModule Include=\"own.mjs\" Module=\"wasi:cli/stderr@0.3\" />", "", false)]
    [InlineData("JsModule", "<NetWasmJavaScriptModule Include=\"wasi:cli/stdout\" HostSupplied=\"true\" />", "", false)]
    [InlineData("Exe", "", "<NetWasmRawWasm>true</NetWasmRawWasm><NetWasmPublishTarget>browser</NetWasmPublishTarget>", false)]
    [InlineData("Library", "", "<NetWasmRawWasm>true</NetWasmRawWasm>", false)]
    [InlineData("Exe", "", "", false)]
    public void OnlyAGeneratedHostOfAnAppTakesItsOutput(string outputType, string item, string properties, bool expected)
    {
        Project("App", outputType, item, properties, files: ["own.mjs"]);

        var (exit, output) = Run("App", "ProbeModules");

        Assert.True(exit == 0, output);
        Assert.Equal([expected ? "true" : "false"], Lines(output, "__TAKES_OUTPUT__"));
    }

    // The hosts that the build writes, a command's too, give the program its symbols files with one call, whatever the app
    // serves itself. A host that the build does not write only mounts them, and a component has no JavaScript host.
    [Theory]
    [InlineData("JsModule", "", "", true)]
    [InlineData("JsModule", "", "<NetWasmJavaScriptHosts>custom</NetWasmJavaScriptHosts>", true)]
    [InlineData("JsModule", "", "<NetWasmJavaScriptHosts>page;worker;node</NetWasmJavaScriptHosts>", true)]
    [InlineData("JsModule", "<NetWasmJavaScriptModule Include=\"own.mjs\" Module=\"wasi:filesystem/preopens\" />", "", true)]
    [InlineData("Exe", "", "<NetWasmRawWasm>true</NetWasmRawWasm><NetWasmPublishTarget>browser</NetWasmPublishTarget>", true)]
    [InlineData("Exe", "", "<NetWasmRawWasm>true</NetWasmRawWasm>", true)]
    [InlineData("Library", "", "<NetWasmRawWasm>true</NetWasmRawWasm>", false)]
    [InlineData("Exe", "", "", false)]
    [InlineData("Library", "", "", false)]
    public void OnlyAGeneratedHostGivesTheProgramItsSymbols(string outputType, string item, string properties, bool expected)
    {
        Project("App", outputType, item, properties, files: ["own.mjs"]);

        var (exit, output) = Run("App", "ProbeModules");

        Assert.True(exit == 0, output);
        Assert.Equal([expected ? "true" : "false"], Lines(output, "__GIVES_SYMBOLS__"));
    }

    [Fact]
    public void AHostSuppliedDeclarationDoesNotFlowToConsumers()
    {
        Project("Lib", "Library", """<NetWasmJavaScriptModule Include="lib.mjs" Module="lib.module" />""", files: ["lib.mjs"]);

        var (exit, output) = Run("Lib", "ProbeFlowed");

        Assert.True(exit == 0, output);
        Assert.Equal([$"lib.module|Lib|{Path.Combine(_root, "Lib", "lib.mjs")}"], Lines(output, "__FLOWED__"));
    }

    private void Project(
        string name,
        string outputType,
        string items,
        string properties = "",
        string[]? references = null,
        string[]? files = null)
    {
        var directory = Path.Combine(_root, name);
        Directory.CreateDirectory(directory);
        foreach (var file in files ?? [])
        {
            File.WriteAllText(Path.Combine(directory, file), "export {};");
        }
        var repository = FindRepositoryRoot();
        var sdkRoot = Path.Combine(repository, "src/NetWasm.Sdk/Sdk");
        var referenceItems = string.Concat((references ?? []).Select(reference =>
            $"""<ProjectReference Include="../{reference}/{reference}.csproj" />"""));
        File.WriteAllText(Path.Combine(directory, $"{name}.csproj"), $"""
            <Project>
              <Import Project="{Path.Combine(repository, "eng/NetWasm.PackageVersions.props")}" />
              <Import Project="{sdkRoot}/Sdk.props" />
              <PropertyGroup>
                <TargetFramework>netwasm0.1</TargetFramework>
                <OutputType>{outputType}</OutputType>
                <Configuration>Release</Configuration>
                <Platform>AnyCPU</Platform>
                <RuntimeIdentifier>test-rid</RuntimeIdentifier>
                <!-- No restore runs here, so a design-time build resolves no packages. -->
                <DesignTimeBuild>true</DesignTimeBuild>
                {properties}
              </PropertyGroup>
              <ItemGroup>{items}{referenceItems}</ItemGroup>
              <Import Project="{sdkRoot}/Sdk.targets" />
              <Target Name="ProbeModules" DependsOnTargets="_NetWasmMergeJavaScriptModules">
                <Message Importance="High" Text="__MODULE__%(NetWasmJavaScriptModule.Module)|%(NetWasmJavaScriptModule.NetWasmJavaScriptModuleOwner)|%(NetWasmJavaScriptModule.FullPath)"
                         Condition="'@(NetWasmJavaScriptModule)' != '' AND '%(NetWasmJavaScriptModule.HostSupplied)' != 'true'" />
                <Message Importance="High" Text="__BUNDLED__%(_NetWasmBundledJavaScriptModule.Module)|%(_NetWasmBundledJavaScriptModule.NetWasmJavaScriptModuleOwner)|%(_NetWasmBundledJavaScriptModule.FullPath)"
                         Condition="'@(_NetWasmBundledJavaScriptModule)' != ''" />
                <Message Importance="High" Text="__SERVED__%(_NetWasmServedWasiInterface.Identity)|%(_NetWasmServedWasiInterface.Path)"
                         Condition="'@(_NetWasmServedWasiInterface)' != ''" />
                <Message Importance="High" Text="__AT_ONCE__$(_NetWasmHostFilesAnswerAtOnce)" />
                <Message Importance="High" Text="__TAKES_OUTPUT__$(_NetWasmHostTakesOutput)" />
                <Message Importance="High" Text="__GIVES_SYMBOLS__$(_NetWasmHostGivesSymbols)" />
              </Target>
              <Target Name="ProbeFlowed" DependsOnTargets="GetNetWasmJavaScriptModules">
                <Message Importance="High" Text="__FLOWED__%(_NetWasmFlowedJavaScriptModule.Module)|%(_NetWasmFlowedJavaScriptModule.NetWasmJavaScriptModuleOwner)|%(_NetWasmFlowedJavaScriptModule.Identity)"
                         Condition="'@(_NetWasmFlowedJavaScriptModule)' != ''" />
              </Target>
            </Project>
            """);
    }

    private (int ExitCode, string Output) Run(string project, string target)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = FindRepositoryRoot(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        foreach (var argument in new[]
                 {
                     "msbuild", Path.Combine(_root, project, $"{project}.csproj"), $"/t:{target}",
                     "/nologo", "/v:minimal", "/m:1", "/nr:false",
                 })
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        process.Start();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult());
    }

    private static string[] Lines(string output, string prefix) =>
    [
        .. output.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
            .Select(line => line[prefix.Length..]),
    ];

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "src/NetWasm.Sdk/Sdk/Sdk.props")))
        {
            directory = directory.Parent;
        }
        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
