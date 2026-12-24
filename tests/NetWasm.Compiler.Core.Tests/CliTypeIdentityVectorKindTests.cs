// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

// CoreLib's vector types move as one Wasm v128 value, whatever their fields; a program's or library's own type of the
// same name is an ordinary struct, as on desktop .NET, whose JIT gives only CoreLib's the vector registers.
public sealed class CliTypeIdentityVectorKindTests
{
    private static readonly AssemblyIdentity Core = new(CoreLibrary.Name);
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Theory]
    [InlineData("System.Numerics", "Vector2")]
    [InlineData("System.Numerics", "Vector3")]
    [InlineData("System.Numerics", "Vector4")]
    [InlineData("System.Numerics", "Quaternion")]
    [InlineData("System.Numerics", "Plane")]
    [InlineData("System.Numerics", "Vector`1")]
    [InlineData("System.Runtime.Intrinsics", "Vector64`1")]
    [InlineData("System.Runtime.Intrinsics", "Vector128`1")]
    public void ACoreLibVectorTypeIsOneV128ValueAndAnotherAssembliesTypeOfTheNameIsAStruct(string @namespace, string name)
    {
        var own = CliTypeIdentity.Named(Core, @namespace, name, true);
        var namesake = CliTypeIdentity.Named(Program, @namespace, name, true);

        Assert.Equal(CliValueKind.V128, own.StackKind);
        Assert.Equal(CliValueKind.ValueType, namesake.StackKind);
        Assert.Equal(name, namesake.FullName![(@namespace.Length + 1)..]);
    }

    [Fact]
    public void AnInstantiationTakesItsDefinitionsKind()
    {
        var own = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Core, "System.Runtime.Intrinsics", "Vector128`1", true), [Int32]);
        var namesake = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Program, "System.Runtime.Intrinsics", "Vector128`1", true), [Int32]);

        Assert.Equal(CliValueKind.V128, own.StackKind);
        Assert.Equal(CliValueKind.ValueType, namesake.StackKind);
        Assert.Equal("System.Runtime.Intrinsics.Vector128`1", own.ElementType!.CoreLibFullName);
        Assert.Null(namesake.ElementType!.CoreLibFullName);
    }
}
