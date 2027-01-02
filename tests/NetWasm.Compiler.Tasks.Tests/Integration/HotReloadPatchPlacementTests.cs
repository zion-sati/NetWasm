// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;

namespace NetWasm.Compiler.Tasks.Tests.Integration;

// The compiler writes what it says about a hot-reload build, and an edit's patch, beside the core module, and a site's files
// are found beside the module it serves.
public sealed class HotReloadPatchPlacementTests : IDisposable
{
    // The compiler's module and the linked one, which lack the edits in the load patch.
    private static readonly string[] Behind = ["App.core.wasm", "App.core.wasm.load.wasm", "App.wasm"];

    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-hot-reload-patch-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task AnEditsPatchIsBesideTheLinkedModuleUntilTheNextEdit()
    {
        await File.WriteAllTextAsync(At("App.core.wasm.patch.wasm"), "first", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(At("App.core.wasm.load.wasm"), "load", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(At("App.core.wasm.hot-reload.json"), "build", TestContext.Current.CancellationToken);
        await LinkAsync("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll");
        Assert.Equal("first", await File.ReadAllTextAsync(At("App.wasm.patch.wasm"), TestContext.Current.CancellationToken));
        Assert.Equal("build", await File.ReadAllTextAsync(At("App.wasm.hot-reload.json"), TestContext.Current.CancellationToken));

        Assert.Equal("load", await File.ReadAllTextAsync(At("App.wasm.load.wasm"), TestContext.Current.CancellationToken));

        // An edit without one needs a new start, and a whole module no load patch.
        File.Delete(At("App.core.wasm.patch.wasm"));
        File.Delete(At("App.core.wasm.load.wasm"));
        await LinkAsync("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll");
        Assert.False(File.Exists(At("App.wasm.patch.wasm")));
        Assert.False(File.Exists(At("App.wasm.load.wasm")));
        Assert.True(File.Exists(At("App.wasm.hot-reload.json")));

        // A build without hot reload leaves neither.
        await LinkAsync("/sdk/MSBuild.dll");
        Assert.False(File.Exists(At("App.wasm.hot-reload.json")));
    }

    // Only dotnet watch keeps a program that could take one.
    [Fact]
    public async Task ABuildThatNothingWatchesPlacesNone()
    {
        await File.WriteAllTextAsync(At("App.core.wasm.patch.wasm"), "first", TestContext.Current.CancellationToken);
        await LinkAsync("/sdk/MSBuild.dll");
        Assert.False(File.Exists(At("App.wasm.patch.wasm")));
    }

    // While the development server holds the requests for it, a module stays as it was and the load patch is the build's output.
    [Theory]
    [InlineData("true", "/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", true)]
    [InlineData("false", "/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll", false)]
    [InlineData("true", "/sdk/MSBuild.dll", false)]
    public async Task ABuildLeavesAModuleThatLacksEditsOnlyWhereItsRequestsAreHeld(string held, string msbuild, bool leaves)
    {
        foreach (var name in Behind)
        {
            await File.WriteAllTextAsync(At(name), name, TestContext.Current.CancellationToken);
        }

        var output = await RunAsync(msbuild, "-t:_NetWasmDecideLoadPatch", "-p:_NetWasmSiteTakesLoadPatches=" + held, "-getProperty:_NetWasmLoadPatch,_NetWasmNewestModulePath");

        Assert.Equal(leaves, File.Exists(At("App.core.wasm")));
        Assert.Equal(leaves, File.Exists(At("App.core.wasm.load.wasm")));
        Assert.Contains($"\"_NetWasmLoadPatch\": \"{(leaves ? "true" : "false")}\"", output, StringComparison.Ordinal);
        Assert.Contains(leaves ? "App.core.wasm.load.wasm\"" : "App.core.wasm\"", output, StringComparison.Ordinal);
    }

    // The first edit has a whole module before it, and a build that was stopped may have left none.
    [Theory]
    [InlineData("App.core.wasm", false)]
    [InlineData("App.wasm", false)]
    [InlineData(null, true)]
    public async Task ALoadPatchNeedsTheModulesItIsFor(string? missing, bool made)
    {
        foreach (var name in Behind.Where(name => name != missing && !name.EndsWith(".load.wasm", StringComparison.Ordinal)))
        {
            await File.WriteAllTextAsync(At(name), name, TestContext.Current.CancellationToken);
        }

        var output = await RunAsync("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll",
            "-t:_NetWasmDecideLoadPatch", "-p:_NetWasmSiteTakesLoadPatches=true", "-getProperty:_NetWasmLoadPatch,_NetWasmNewestModulePath");

        Assert.Contains($"\"_NetWasmLoadPatch\": \"{(made ? "true" : "false")}\"", output, StringComparison.Ordinal);
        Assert.Contains("App.core.wasm\"", output, StringComparison.Ordinal);
    }

    private string At(string name) => Path.Combine(_root, name);

    private Task<string> LinkAsync(string msbuild) => RunAsync(msbuild);

    private async Task<string> RunAsync(string msbuild, params string[] arguments)
    {
        var assets = Path.Combine(AppContext.BaseDirectory, "IntegrationAssets");
        File.Copy(Path.Combine(assets, "global.json"), At("global.json"), overwrite: true);
        await File.WriteAllTextAsync(At("Link.proj"), """
            <Project DefaultTargets="NetWasmCompilerTasksLinkRawModule">
              <PropertyGroup>
                <TargetFramework>netwasm0.1</TargetFramework>
                <OutputType>Exe</OutputType>
                <Configuration>Debug</Configuration>
                <NetWasmOptimization>O0</NetWasmOptimization>
                <NetWasmRawWasm>true</NetWasmRawWasm>
                <NetWasmCoreModuleOutputPath>$(MSBuildThisFileDirectory)App.core.wasm</NetWasmCoreModuleOutputPath>
                <NetWasmOutputPath>$(MSBuildThisFileDirectory)App.wasm</NetWasmOutputPath>
              </PropertyGroup>
              <Import Project="$(CompilerTargets)" />
              <Target Name="NetWasmCompilerTasksLinkRawModule" />
            </Project>
            """, TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo("dotnet") { WorkingDirectory = _root, UseShellExecute = false, RedirectStandardOutput = true };
        foreach (var argument in (string[])
        [
            "msbuild", "Link.proj", "-nologo", "-v:q", "-p:CompilerTargets=" + Path.Combine(assets, "NetWasm.Compiler.Tasks.targets"),
            "-p:_NetWasmMSBuildPath=" + msbuild, .. arguments,
        ]) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, output);
        return output;
    }
}
