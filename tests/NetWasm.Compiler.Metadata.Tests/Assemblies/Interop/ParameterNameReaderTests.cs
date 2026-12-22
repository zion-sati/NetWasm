// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class ParameterNameReaderTests
{
    [Fact]
    public void EachParameterHasItsNameOrNone()
    {
        using var assembly = CompiledAssembly.Of("""
            public sealed class NoteAttribute : System.Attribute { }
            public static class Calls { [return: Note] public static int Go(int first, int second) => first; }
            """);
        var method = assembly.Reader.GetMethodDefinition(assembly.Method("Go"));
        var reader = new ParameterNameReader();

        Assert.Equal(["first", "second", ""], reader.Read(assembly.Reader, method, 3));
        Assert.Equal(["first"], reader.Read(assembly.Reader, method, 1));
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, method, 1));
    }
}
