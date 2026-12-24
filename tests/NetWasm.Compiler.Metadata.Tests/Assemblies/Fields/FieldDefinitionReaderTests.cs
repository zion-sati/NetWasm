// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Fields;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Fields;

public sealed class FieldDefinitionReaderTests
{
    [Fact]
    public void AFieldsModelIsWhatItsDefinitionSays()
    {
        using var assembly = CompiledAssembly.Of("""
            using System.Runtime.InteropServices;
            public class Fields
            {
                public const int Literal = 7;
                public static readonly int ReadOnly = 1;
                private int _hidden;
                protected int Family;
                public int Get() => _hidden;
            }
            [StructLayout(LayoutKind.Explicit)] public struct Layout { [FieldOffset(8), MarshalAs(UnmanagedType.U1)] public bool Flag; }
            """);
        var tables = assembly.Tables();
        var reader = new FieldDefinitionReader(new LiteralValueReader(), new FieldMarshallingReader());
        var owner = new EntityKey(assembly.Identity, 0x02000002);
        FieldDefinitionModel Read(string name) => reader.Read(tables, owner, assembly.Field(name));

        Assert.Equal((7UL, true, true, true, false, null), (Read("Literal").LiteralValue, Read("Literal").IsLiteral, Read("Literal").IsStatic,
            Read("Literal").IsPublic, Read("Literal").IsPrivate, Read("Literal").ExplicitOffset));
        Assert.Equal((null, false, true), (Read("ReadOnly").LiteralValue, Read("ReadOnly").IsLiteral, Read("ReadOnly").IsInitOnly));
        Assert.Equal((true, false, false, false), (Read("_hidden").IsPrivate, Read("_hidden").IsPublic, Read("_hidden").IsStatic, Read("_hidden").IsInitOnly));
        Assert.Equal((false, false), (Read("Family").IsPrivate, Read("Family").IsPublic));
        Assert.Equal((8, UnmanagedType.U1, false, null, null), (Read("Flag").ExplicitOffset, Read("Flag").MarshalAs, Read("Flag").HasComplexMarshalAs,
            Read("Flag").MarshalAsSizeConst, Read("Flag").MarshalAsArraySubType));
        Assert.Equal((assembly.Key(assembly.Field("Flag")), owner, "primitive:bool"),
            (Read("Flag").Key, Read("Flag").DeclaringType, Read("Flag").SignatureType.CanonicalName));
        Assert.Throws<ArgumentNullException>("tables", () => reader.Read(null!, owner, assembly.Field("Flag")));
    }
}
