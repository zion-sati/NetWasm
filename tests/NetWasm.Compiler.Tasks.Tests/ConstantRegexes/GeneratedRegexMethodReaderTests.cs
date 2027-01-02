// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class GeneratedRegexMethodReaderTests
{
    [Fact]
    public void ReadsTheMethodsCallsCanCall()
    {
        using var folder = new TemporaryFolder();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("Generated"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("Generated");
        foreach (var (type, method) in new[] { ("Other.Calls", "First"), ("NetWasm.GeneratedRegexes.Patterns", "Second"), ("NetWasm.GeneratedRegexes.Calls", "New_1") })
        {
            var definition = module.DefineType(type, TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
            definition.DefineMethod(method, MethodAttributes.Public | MethodAttributes.Static, typeof(void), []).GetILGenerator().Emit(OpCodes.Ret);
            definition.CreateType();
        }
        var path = folder.PathTo("Generated.dll");
        assembly.Save(path);

        var (name, found) = Assert.Single(new GeneratedRegexMethodReader().Read(path));

        Assert.Equal(("New_1", "Generated", 0x06000003), (name, found.Assembly, found.MetadataToken));
        Assert.Throws<ArgumentException>(() => new GeneratedRegexMethodReader().Read(""));
    }
}
