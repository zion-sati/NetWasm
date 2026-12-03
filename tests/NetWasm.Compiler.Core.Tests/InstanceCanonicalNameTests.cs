// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

public sealed class InstanceCanonicalNameTests
{
    private static readonly AssemblyIdentity Assembly = new("Names");
    private static readonly CliTypeIdentity First = CliTypeIdentity.Named(Assembly, "Example", "First", false);
    private static readonly CliTypeIdentity Second = CliTypeIdentity.Named(Assembly, "Example", "Second", false);

    [Fact]
    public void AMethodCopyNamesItsOwnParts()
    {
        var signature = new MethodSignatureModel(First, []);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 2), "Get", true, signature, 0);
        var method = new MethodInstanceModel(definition, First, [], signature);
        var name = method.CanonicalName;
        var moved = method with { DeclaringType = Second };
        var generic = method with { MethodArguments = [Second] };

        Assert.Equal($"{First.CanonicalName}::0x06000001", name);
        Assert.Equal($"{Second.CanonicalName}::0x06000001", moved.CanonicalName);
        Assert.Equal($"{First.CanonicalName}::0x06000001<{Second.CanonicalName}>", generic.CanonicalName);
        Assert.Same(name, method.CanonicalName);
    }

    [Fact]
    public void ANamedInstanceEqualsAnUnnamedOne()
    {
        var signature = new MethodSignatureModel(First, []);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 2), "Get", true, signature, 0);
        var named = new MethodInstanceModel(definition, First, [], signature);
        _ = named.CanonicalName;
        var unnamed = new MethodInstanceModel(definition, First, [], signature);

        Assert.Equal(named, unnamed);
        Assert.Equal(named.GetHashCode(), unnamed.GetHashCode());
    }

    [Fact]
    public void AFieldCopyNamesItsOwnDeclaringType()
    {
        var definition = new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 2), "Value", CliValueKind.I4, false);
        var field = new FieldInstanceModel(definition, First, First);
        var name = field.CanonicalName;

        Assert.Equal($"{First.CanonicalName}::0x04000001", name);
        Assert.Equal($"{Second.CanonicalName}::0x04000001", (field with { DeclaringType = Second }).CanonicalName);
        Assert.Equal(field, new FieldInstanceModel(definition, First, First));
    }
}
