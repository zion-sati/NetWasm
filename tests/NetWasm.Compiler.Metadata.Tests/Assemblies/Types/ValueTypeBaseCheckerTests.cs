// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Types;

public sealed class ValueTypeBaseCheckerTests
{
    [Fact]
    public void AValueTypeDerivesFromValueTypeOrEnum()
    {
        using var assembly = CompiledAssembly.Of("""
            public struct Struct { }
            public enum Enum { None }
            public class Class { }
            public class Derived : Class { }
            public class Generic : System.Collections.Generic.List<int> { }
            public interface Interface { }
            public class Elsewhere : System.Collections.Generic.Comparer<int> { public override int Compare(int a, int b) => 0; }
            public class Note : System.Attribute { }
            """);
        var checker = new ValueTypeBaseChecker();
        string[] names = ["Struct", "Enum", "Class", "Derived", "Generic", "Interface", "Elsewhere", "Note"];

        Assert.Equal(["Struct", "Enum"], names
            .Where(name => checker.Check(assembly.Reader, assembly.Reader.GetTypeDefinition(assembly.Type(name)).BaseType)));
        Assert.Throws<ArgumentNullException>("reader", () => checker.Check(null!, default));
    }
}
