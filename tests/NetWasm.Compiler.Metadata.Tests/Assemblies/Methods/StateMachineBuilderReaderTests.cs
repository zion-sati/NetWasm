// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Methods;

public sealed class StateMachineBuilderReaderTests
{
    [Fact]
    public void AMachinesBuilderIsTheTypeOfItsField()
    {
        using var assembly = CompiledAssembly.Of("""
            public class Work { public async System.Threading.Tasks.Task Run() => await System.Threading.Tasks.Task.Yield(); }
            """);
        var reader = new StateMachineBuilderReader();
        var machine = assembly.Reader.TypeDefinitions.Single(handle =>
            assembly.Reader.GetString(assembly.Reader.GetTypeDefinition(handle).Name).StartsWith("<Run>", StringComparison.Ordinal));

        Assert.Equal("System.Runtime.CompilerServices.AsyncTaskMethodBuilder", reader.Read(assembly.Reader, machine, assembly.Signatures)!.FullName);
        Assert.Null(reader.Read(assembly.Reader, assembly.Type("Work"), assembly.Signatures));
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, machine, assembly.Signatures));
    }
}
