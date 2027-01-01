// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tasks.Tests.ComponentModel;

public sealed class BarebonesComponentServicesTests
{
    [Fact]
    public void ABarebonesProgramsImportsAreCheckedByTheNamesItGivesThem()
    {
        using var ordinary = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        using var barebones = new ServiceCollection().AddNetWasmCompiler().UseBarebonesComponents().BuildServiceProvider();

        Assert.IsType<ComponentImportModuleValidator>(ordinary.GetRequiredService<IComponentImportModuleValidator>());
        Assert.IsType<BarebonesComponentImportValidator>(barebones.GetRequiredService<IComponentImportModuleValidator>());
    }

    [Fact]
    public void ServicesAreRequired() =>
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).UseBarebonesComponents());
}
