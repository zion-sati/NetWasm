// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Security;

namespace NetWasm.Sdk.Pack.Tests;

public sealed class SdkImportTests
{
    // Visual Studio's MSBuild finds Microsoft.NET.Sdk through its SDK resolver, not in the Sdks folder
    // MSBuildSDKsPath names.
    [Fact]
    public async Task ProjectLoadsWhereTheSdksFolderHasNoDotNetSdk()
    {
        var root = Directory.CreateTempSubdirectory("netwasm-sdk-import-").FullName;
        try
        {
            var sdk = SecurityElement.Escape(Path.Combine(FindRepositoryRoot(), "src/NetWasm.Sdk/Sdk"));
            var versions = SecurityElement.Escape(Path.Combine(FindRepositoryRoot(), "eng/NetWasm.PackageVersions.props"));
            var projectPath = Path.Combine(root, "Import.csproj");
            await File.WriteAllTextAsync(projectPath, $"""
                <Project>
                  <Import Project="{versions}" />
                  <Import Project="{sdk}/Sdk.props" />
                  <PropertyGroup>
                    <TargetFramework>net10.0-netwasm</TargetFramework>
                  </PropertyGroup>
                  <Import Project="{sdk}/Sdk.targets" />
                </Project>
                """, TestContext.Current.CancellationToken);
            using var process = Process.Start(new ProcessStartInfo("dotnet",
            [
                "msbuild", projectPath, "-nologo", $"-p:MSBuildSDKsPath={Path.Combine(root, "Sdks")}",
                "-getProperty:TargetPlatformIdentifier"
            ])
            {
                WorkingDirectory = FindRepositoryRoot(),
                RedirectStandardOutput = true,
                RedirectStandardError = true
            })!;
            var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);

            Assert.True(process.ExitCode == 0, output + await error);
            Assert.Equal("netwasm", output.Trim());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "src/NetWasm.Sdk/Sdk/Sdk.props")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }
}
