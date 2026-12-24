// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class ConstantFieldStorageReaderTests
{
    private static readonly AssemblyIdentity Fixture = new("Storage");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Enum = CliTypeIdentity.Named(Fixture, "Fixture", "Color", true);
    private static readonly CliTypeIdentity Struct = CliTypeIdentity.Named(Fixture, "Fixture", "Point", true);
    private static readonly CliTypeIdentity Class = CliTypeIdentity.Named(Fixture, "Fixture", "Node", false);

    private readonly ConstantFieldStorageReader _reader = new(new Definitions());

    [Fact]
    public void AReferenceAPrimitiveAndAnEnumHoldConstants()
    {
        Assert.Equal(new ConstantFieldStorage(true, Class), _reader.Read(Class));
        Assert.Equal(new ConstantFieldStorage(false, Int32), _reader.Read(Int32));
        Assert.Equal(new ConstantFieldStorage(false, Int32), _reader.Read(Enum));
    }

    [Fact]
    public void AStructAPointerAndAParameterDoNot()
    {
        Assert.Null(_reader.Read(Struct));
        Assert.Null(_reader.Read(CliTypeIdentity.GenericParameter(false, 0)));
        Assert.Null(_reader.Read(CliTypeIdentity.GenericParameter(true, 0)));
        Assert.Null(_reader.Read(CliTypeIdentity.UnmanagedPointer(Int32)));
        Assert.Null(_reader.Read(CliTypeIdentity.ManagedByReference(Int32)));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
    }

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) => type.Equals(Enum)
            ? new TypeDefinitionModel(new(Fixture, 0x02000001), "Fixture", "Color", true, [], []) { IsEnum = true, EnumUnderlyingType = Int32 }
            : new TypeDefinitionModel(new(Fixture, 0x02000002), "Fixture", "Point", true, [], []);
    }
}
