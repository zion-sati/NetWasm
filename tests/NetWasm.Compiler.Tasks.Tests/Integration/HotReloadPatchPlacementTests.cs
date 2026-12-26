// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;

namespace NetWasm.Compiler.Tasks.Tests.Integration;

// The compiler writes what it says about a hot-reload build, and an edit's patch, beside the core module, and a site's files
// are found beside the module it serves.
public sealed class HotReloadPatchPlacementTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("netwasm-hot-reload-patch-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task AnEditsPatchIsBesideTheLinkedModuleUntilTheNextEdit()
    {
        await File.WriteAllTextAsync(At("App.core.wasm.patch.wasm"), "first", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(At("App.core.wasm.hot-reload.json"), "build", TestContext.Current.CancellationToken);
        await LinkAsync("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll");
        Assert.Equal("first", await File.ReadAllTextAsync(At("App.wasm.patch.wasm"), TestContext.Current.CancellationToken));
        Assert.Equal("build", await File.ReadAllTextAsync(At("App.wasm.hot-reload.json"), TestContext.Current.CancellationToken));

        // An edit without one needs a new start.
        File.Delete(At("App.core.wasm.patch.wasm"));
        await LinkAsync("/sdk/DotnetTools/dotnet-watch/11.0.101/tools/MSBuild.dll");
        Assert.False(File.Exists(At("App.wasm.patch.wasm")));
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

    private string At(string name) => Path.Combine(_root, name);

    private async Task LinkAsync(string msbuild)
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
        foreach (var argument in new[]
        {
            "msbuild", "Link.proj", "-nologo", "-v:q", "-p:CompilerTargets=" + Path.Combine(assets, "NetWasm.Compiler.Tasks.targets"),
            "-p:_NetWasmMSBuildPath=" + msbuild,
        }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, output);
    }
}
