// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Tests.Analysis.Attributes;

// As upstream's PseudoCustomAttribute for a type: SerializableAttribute where the type is Serializable, ComImportAttribute
// where it is Import, for a filter of object, Attribute or that attribute type; anything else, and a target that is no
// class or struct, has none.
public sealed class PseudoAttributeSelectorTests
{
    private static readonly AssemblyIdentity Assembly = new("Pseudo");
    private static readonly CliTypeIdentity ObjectType = CliTypeIdentity.Named(Assembly, "System", "Object", false);
    private static readonly CliTypeIdentity AttributeType = CliTypeIdentity.Named(Assembly, "System", "Attribute", false);
    private static readonly CliTypeIdentity SerializableType = CliTypeIdentity.Named(Assembly, "System", "SerializableAttribute", false);
    private static readonly CliTypeIdentity ComImportType =
        CliTypeIdentity.Named(Assembly, "System.Runtime.InteropServices", "ComImportAttribute", false);
    private static readonly CliTypeIdentity Target = CliTypeIdentity.Named(Assembly, "Fixture", "Target", false);
    private static readonly AttributeConstructionPlan Serializable = Plan(SerializableType);
    private static readonly AttributeConstructionPlan ComImport = Plan(ComImportType);

    [Theory]
    [InlineData("object", "serializable import", "Serializable,ComImport")]
    [InlineData("Attribute", "import", "ComImport")]
    [InlineData("ComImport", "serializable import", "ComImport")]
    [InlineData("ComImport", "serializable", "")]
    [InlineData("Serializable", "import", "")]
    [InlineData("other", "serializable import", "")]
    public void SelectsThePseudoAttributesTheFlagsAndFilterName(string filter, string flags, string expected)
    {
        var selector = AsSelector(new PseudoAttributeSelector(new Definitions(
            (flags.Contains("serializable", StringComparison.Ordinal) ? 0x2000 : 0) | (flags.Contains("import", StringComparison.Ordinal) ? 0x1000 : 0)),
            ObjectType, AttributeType, Serializable, ComImport));
        var filterType = filter switch
        {
            "object" => ObjectType,
            "Attribute" => AttributeType,
            "ComImport" => ComImportType,
            "Serializable" => SerializableType,
            _ => CliTypeIdentity.Named(Assembly, "Fixture", "OtherAttribute", false),
        };

        var selected = selector.Select(Target, filterType);

        Assert.Equal(expected, string.Join(",", selected.Select(plan => plan == Serializable ? "Serializable" : "ComImport")));
    }

    // A selector without a ComImportAttribute plan, or without either, an array target, and missing arguments.
    [Fact]
    public void AMissingPlanOrANonTypeTargetSelectsNothing()
    {
        var withoutComImport = AsSelector(new PseudoAttributeSelector(new Definitions(0x1000), ObjectType, AttributeType, Serializable, null));

        Assert.Empty(withoutComImport.Select(Target, ObjectType));
        var withoutEither = AsSelector(new PseudoAttributeSelector(new Definitions(0x3000), ObjectType, AttributeType, null, null));
        Assert.Empty(withoutEither.Select(Target, ComImportType));
        Assert.Empty(withoutEither.Select(Target, AttributeType));
        Assert.Empty(withoutComImport.Select(CliTypeIdentity.SzArray(Target), ObjectType));
        Assert.Throws<ArgumentNullException>(() => withoutComImport.Select(null!, ObjectType));
        Assert.Throws<ArgumentNullException>(() => withoutComImport.Select(Target, null!));
        Assert.Throws<ArgumentNullException>(() => new PseudoAttributeSelector(null!, ObjectType, AttributeType, null, null));
    }

    private static IPseudoAttributeSelector AsSelector(IPseudoAttributeSelector selector) => selector;

    private static AttributeConstructionPlan Plan(CliTypeIdentity type)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var constructor = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), ".ctor", false, signature, 1);
        return new(type, new MethodInstanceModel(constructor, type, [], signature), [], []);
    }

    private sealed class Definitions(int attributes) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Assembly, 0x02000002), "Fixture", "Target", false, [], []) { Attributes = attributes };
    }
}
