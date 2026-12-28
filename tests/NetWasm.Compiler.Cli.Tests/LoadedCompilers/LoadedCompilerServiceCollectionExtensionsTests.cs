// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class LoadedCompilerServiceCollectionExtensionsTests
{
    // Only Linux has a file that names the program of a process.
    [Theory]
    [InlineData(true, typeof(LinuxProgramPathReader))]
    [InlineData(false, typeof(ModuleProgramPathReader))]
    public void EachSystemReadsTheProgramOfAProcessItsOwnWay(bool isLinux, Type reader)
    {
        var services = new ServiceCollection();
        services.AddUnixLoadedCompilers(isLinux);
        using var provider = services.BuildServiceProvider();

        Assert.IsType(reader, provider.GetRequiredService<IProgramPathReader>());
    }
}
