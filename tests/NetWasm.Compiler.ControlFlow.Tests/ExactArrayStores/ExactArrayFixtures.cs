// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// The types, fields and instructions the exact array store actors' tests share. Sealed and Box`1 are sealed classes,
// Interface a sealed-looking interface, anything else an open class.
internal static class ExactArrayFixtures
{
    public static readonly AssemblyIdentity FixtureAssembly = new("fixture");
    public static readonly EntityKey HolderKey = new(FixtureAssembly, 0x02000009);
    public static readonly EntityKey StringsField = new(FixtureAssembly, 0x04000001);
    public static readonly EntityKey ObjectsField = new(FixtureAssembly, 0x04000002);
    public static readonly CliTypeIdentity Int32Type = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    public static readonly CliTypeIdentity StringType =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity ObjectType =
        CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity SealedClass = Class("Sealed");
    public static readonly CliTypeIdentity OpenClass = Class("Open");
    public static readonly CliTypeIdentity InterfaceType = Class("Interface");
    public static readonly CliTypeIdentity SealedBoxType = CliTypeIdentity.GenericInstantiation(Class("Box`1"), [StringType]);
    public static readonly CliTypeIdentity OpenBoxType =
        CliTypeIdentity.GenericInstantiation(Class("Box`1"), [CliTypeIdentity.GenericParameter(false, 0)]);

    // The sealed `delegate T Make<out T>()`.
    public static readonly CliTypeIdentity MakeOfString = CliTypeIdentity.GenericInstantiation(Class("SealedMake`1"), [StringType]);
    public static readonly CliTypeIdentity MakeOfInt32 = CliTypeIdentity.GenericInstantiation(Class("SealedMake`1"), [Int32Type]);

    public static CilOperand None => new CilOperand.None();

    public static CliTypeIdentity Class(string name) => CliTypeIdentity.Named(FixtureAssembly, "Fixture", name, false);

    public static CliTypeIdentity Of(CliTypeIdentity element) => CliTypeIdentity.SzArray(element);

    public static CilOperand.Entity Field(EntityKey key) => new(key);

    public static CilOperand.FieldInstance Resolved(CliTypeIdentity element) => new(new(
        new FieldDefinitionModel(new(FixtureAssembly, 0x04000003), HolderKey, "Items", CliValueKind.ManagedReference, false),
        CliTypeIdentity.Named(FixtureAssembly, "Fixture", "Holder", false), Of(element)));

    // A method of the type, which takes nothing and gives the result.
    public static CilOperand.MethodInstance Method(CliTypeIdentity declaringType, CliTypeIdentity result)
    {
        var signature = MethodSignatureModel.Create(result.StackKind) with { ReturnSignatureType = result };
        return new(new(new MethodDefinitionModel(new(FixtureAssembly, 0x06000001), HolderKey, "Run", true, signature, 0),
            declaringType, [], signature));
    }

    // An instruction whose offset is its index.
    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? None);

    // The entry stacks of the given offsets, each as deep as stated.
    public static IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> Stacks(params (int Offset, int Depth)[] depths) =>
        depths.ToDictionary(static entry => entry.Offset,
            static entry => Enumerable.Repeat(CliValueKind.ManagedReference, entry.Depth).ToImmutableArray());
}

internal sealed class FixtureTypes : ITypeDefinitionResolver
{
    public List<string> Resolved { get; } = [];

    public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
    {
        var name = identity.CanonicalName;
        Resolved.Add(name);
        return new TypeDefinitionModel(ExactArrayFixtures.HolderKey, "Fixture", name, false, [], [])
        {
            IsSealed = name.Contains("Sealed", StringComparison.Ordinal) || name.Contains("Box`1", StringComparison.Ordinal) ||
                name.Contains("Interface", StringComparison.Ordinal),
            IsInterface = name.Contains("Interface", StringComparison.Ordinal),
            GenericParameterVariances = name.Contains("Make", StringComparison.Ordinal) ? [CliGenericVariance.Covariant] : [],
        };
    }
}

internal sealed class FixtureFields : IFieldRepository
{
    public FieldDefinitionModel GetField(EntityKey key) =>
        new(key, ExactArrayFixtures.HolderKey, "Cache", CliValueKind.ManagedReference, true)
        {
            SignatureType = ExactArrayFixtures.Of(key == ExactArrayFixtures.StringsField
                ? ExactArrayFixtures.StringType
                : ExactArrayFixtures.ObjectType),
        };
}
