// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;

namespace NetWasm.Testing.CompilerHost.Tests;

public sealed class CompilerHostRuntimeConfigurationTests
{
    [Fact]
    public void AOneCompileProcessGathersNoProfile()
    {
        using var configuration = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "NetWasm.Testing.CompilerHost.runtimeconfig.json")));

        var properties = configuration.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");

        Assert.False(properties.GetProperty("System.Runtime.TieredPGO").GetBoolean());
    }
}
