// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The first kind of field a store of a whole value may change: a struct or a type not known may hold a field of any
// value type, a primitive, pointer or address only a primitive's own value, and a reference none.
public sealed class OverwrittenContainerFinderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    [Theory]
    [InlineData("unknown", "Struct")]
    [InlineData("struct", "Struct")]
    [InlineData("type parameter", "Struct")]
    [InlineData("int", "Primitive")]
    [InlineData("pointer", "Primitive")]
    [InlineData("byref", "Primitive")]
    [InlineData("class", "none")]
    [InlineData("array", "none")]
    public void AStoreOverwritesTheFieldsItsValueMayHold(string stored, string expected) =>
        Assert.Equal(expected, new OverwrittenContainerFinder().Find(stored switch
        {
            "unknown" => null,
            "struct" => CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true),
            "type parameter" => CliTypeIdentity.GenericParameter(method: false, 0),
            "int" => CliTypeIdentity.FromStackKind(CliValueKind.I4),
            "pointer" => CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            "byref" => CliTypeIdentity.ManagedByReference(CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            "class" => CliTypeIdentity.Named(Assembly, "Fixture", "Node", isValueType: false),
            "array" => CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            _ => throw new KeyNotFoundException(stored),
        })?.ToString() ?? "none");
}
