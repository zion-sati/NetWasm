// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

public sealed class JSMarshalAsReaderTests
{
    private const string Source = InteropSource.Usings + InteropSource.Attributes + """
        public sealed class NoteAttribute : System.Attribute { }
        public sealed class OtherAttribute<T> : System.Attribute { }
        public static class Calls
        {
            [return: JSMarshalAs<JSType.Number>]
            public static long Marked([JSMarshalAs<JSType.BigInt>] long a, [Note, Other<int>, System.Diagnostics.CodeAnalysis.NotNull] object b) => a;
            public static void Plain(int a) { }
        }
        """;

    [Fact]
    public void EachPositionHasItsMarkersName()
    {
        using var assembly = CompiledAssembly.Of(Source);
        var reader = new JSMarshalAsReader();
        JavaScriptMarshalAs Read(string method, int count) =>
            reader.Read(assembly.Reader, assembly.Reader.GetMethodDefinition(assembly.Method(method)), count);

        Assert.Equal(new JavaScriptMarshalAs(["BigInt", null], "Number"), Read("Marked", 2));
        Assert.Equal(new JavaScriptMarshalAs([], "Number"), Read("Marked", 0));
        Assert.Same(JavaScriptMarshalAs.None, Read("Plain", 1));
        Assert.Throws<ArgumentNullException>("reader", () => reader.Read(null!, default, 0));
    }
}
