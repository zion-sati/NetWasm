// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Compiler.Metadata.Assemblies.Types;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Types;

public sealed class EnumDefinitionValidatorTests
{
    [Fact]
    public void AnEnumKeepsItsValueInOneField()
    {
        using var assembly = CompiledAssembly.Of("public enum Valid { One } public class Plain { }");
        var validator = new EnumDefinitionValidator(new EnumBaseChecker(), new TypeDefinitionNameReader());

        validator.Validate(assembly.Reader, "valid.dll");
        Assert.Throws<ArgumentNullException>("reader", () => validator.Validate(null!, "valid.dll"));
    }

    [Theory]
    [InlineData("public class Bare { public int Other; }", "Bare")]
    [InlineData("namespace Named { public class Bare { } }", "Named.Bare")]
    public void ATypeBasedOnANamesakeIsRejected(string source, string name)
    {
        using var assembly = CompiledAssembly.Of(source);

        var failure = Assert.Throws<CompilerException>(() =>
            new EnumDefinitionValidator(new AnyBase(), new TypeDefinitionNameReader()).Validate(assembly.Reader, "bad.dll"));

        Assert.Equal((DiagnosticCode.UnsupportedMetadata, $"type '{name}' in 'bad.dll' derives from a type named System.Enum but declares " +
            "0 'value__' fields, not one: it is not a valid enum, or its base is a namesake of CoreLib's System.Enum, which is not supported"),
            (failure.Diagnostic.Code, failure.Diagnostic.Message));
    }

    // Takes any base for System.Enum.
    private sealed class AnyBase : IEnumBaseChecker
    {
        public bool Check(MetadataReader reader, EntityHandle baseType) => !baseType.IsNil;
    }
}
