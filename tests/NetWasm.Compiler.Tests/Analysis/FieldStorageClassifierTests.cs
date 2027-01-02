// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A reference type's value is a reference; a number, an enum, a pointer or a vector holds none; a struct, a type
// parameter, a byref, a modified type or a type not known may hold either.
public sealed class FieldStorageClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Node = CliTypeIdentity.Named(Assembly, "Fixture", "Node", isValueType: false);

    [Theory]
    [InlineData("unknown", "Either")]
    [InlineData("struct", "Either")]
    [InlineData("type parameter", "Either")]
    [InlineData("method type parameter", "Either")]
    [InlineData("byref", "Either")]
    [InlineData("modified", "Either")]
    [InlineData("int", "Values")]
    [InlineData("long", "Values")]
    [InlineData("float", "Values")]
    [InlineData("double", "Values")]
    [InlineData("native int", "Values")]
    [InlineData("vector", "Values")]
    [InlineData("enum", "Values")]
    [InlineData("pointer", "Values")]
    [InlineData("class", "References")]
    [InlineData("generic class", "References")]
    [InlineData("array", "References")]
    public void AValueHoldsWhatItsTypeSays(string type, string expected) =>
        Assert.Equal(expected, new FieldStorageClassifier().Classify(type switch
        {
            "unknown" => null,
            "struct" => CliTypeIdentity.Named(Assembly, "Fixture", "Pair", isValueType: true),
            "type parameter" => CliTypeIdentity.GenericParameter(method: false, 0),
            "method type parameter" => CliTypeIdentity.GenericParameter(method: true, 0),
            "byref" => CliTypeIdentity.ManagedByReference(Int),
            "modified" => CliTypeIdentity.Modified(Int, Node, isRequired: true),
            "int" => Int,
            "long" => CliTypeIdentity.FromStackKind(CliValueKind.I8),
            "float" => CliTypeIdentity.FromStackKind(CliValueKind.F4),
            "double" => CliTypeIdentity.FromStackKind(CliValueKind.F8),
            "native int" => CliTypeIdentity.FromStackKind(CliValueKind.NativeInt),
            "vector" => CliTypeIdentity.Named(Assembly, "Fixture", "Vector", isValueType: true).WithStackKind(CliValueKind.V128),
            "enum" => CliTypeIdentity.Named(Assembly, "Fixture", "Color", true, CliValueKind.I4),
            "pointer" => CliTypeIdentity.UnmanagedPointer(Int),
            "class" => Node,
            "generic class" => CliTypeIdentity.GenericInstantiation(Node, [CliTypeIdentity.GenericParameter(method: false, 0)]),
            "array" => CliTypeIdentity.SzArray(Int),
            _ => throw new KeyNotFoundException(type),
        }).ToString());
}
