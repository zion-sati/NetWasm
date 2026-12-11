// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.Json;

namespace NetWasm.Compiler.Cli.Tests;

// The Native AOT nwc's code generation switches, as MSBuild evaluates nwc's project for each runtime it ships on.
public sealed class NativeAotPublishSettingsTests
{
    // A Unix x64 nwc makes no fast tail calls: Unix x64 Native AOT takes a method's jump to its own entry for body code
    // and hijacks the wrong stack slot (dotnet/runtime#135912). Windows x64's unwinder and both arm64 ports handle it,
    // so those keep them.
    [Theory]
    [InlineData("linux-x64", true)]
    [InlineData("win-x64", false)]
    [InlineData("osx-x64", true)]
    [InlineData("linux-arm64", false)]
    [InlineData("osx-arm64", false)]
    [InlineData("win-arm64", false)]
    public void OnlyAUnixX64NwcTurnsFastTailCallsOff(string runtime, bool off)
    {
        var arguments = Evaluate(runtime);

        Assert.Equal(off, arguments.Contains("--codegenopt:FastTailCalls=0"));
    }

    private static string[] Evaluate(string runtime)
    {
        var project = Path.Combine(RepositoryRoot(), "src", "NetWasm.Compiler.Cli", "NetWasm.Compiler.Cli.csproj");
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
                 {
                     "msbuild", project, "-nologo", "-getItem:IlcArg", "-p:TargetFramework=net11.0",
                     $"-p:RuntimeIdentifier={runtime}", "-p:PublishAot=true",
                 })
        {
            start.ArgumentList.Add(argument);
        }
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"dotnet msbuild exited {process.ExitCode}: {output.Result}{error}");
        using var document = JsonDocument.Parse(output.Result);
        return [.. document.RootElement.GetProperty("Items").GetProperty("IlcArg").EnumerateArray()
            .Select(static item => item.GetProperty("Identity").GetString()!)];
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NetWasm.slnx"))) return directory.FullName;
        }
        throw new InvalidOperationException("The repository root holding NetWasm.slnx was not found.");
    }
}
