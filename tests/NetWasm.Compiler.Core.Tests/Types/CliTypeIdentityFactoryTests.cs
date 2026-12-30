// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests.Types;

public sealed class CliTypeIdentityFactoryTests
{
    private static readonly AssemblyIdentity CoreLibrary = new("System.Private.CoreLib");

    public static TheoryData<string, CliValueKind, bool> PrimitiveFacades => new()
    {
        { "Void", CliValueKind.Void, true },
        { "Boolean", CliValueKind.I4, true },
        { "Char", CliValueKind.I4, true },
        { "SByte", CliValueKind.I4, true },
        { "Byte", CliValueKind.I4, true },
        { "Int16", CliValueKind.I4, true },
        { "UInt16", CliValueKind.I4, true },
        { "Int32", CliValueKind.I4, true },
        { "UInt32", CliValueKind.I4, true },
        { "Int64", CliValueKind.I8, true },
        { "UInt64", CliValueKind.I8, true },
        { "Single", CliValueKind.F4, true },
        { "Double", CliValueKind.F8, true },
        { "IntPtr", CliValueKind.NativeInt, true },
        { "UIntPtr", CliValueKind.NativeInt, true },
        { "String", CliValueKind.ManagedReference, false },
        { "Object", CliValueKind.ManagedReference, false },
        { "RuntimeTypeHandle", CliValueKind.I4, true },
        { "RuntimeMethodHandle", CliValueKind.NativeInt, true },
        { "RuntimeFieldHandle", CliValueKind.NativeInt, true },
    };

    // A name says nothing of how an enum is stored: its definition does.
    [Fact]
    public void AnEnumOfTheCoreLibraryIsNamedAsAnyOtherValueType()
    {
        var comparison = CliTypeIdentity.Named(CoreLibrary, "System", "StringComparison", isValueType: true);

        Assert.Equal(CliValueKind.ValueType, comparison.StackKind);
        Assert.Null(comparison.StackStorageType);
    }

    // An enum read from its definition carries its storage, one named by a signature may not.
    [Fact]
    public void TheIdentitiesOfOneTypeAreEqualByOperatorToo()
    {
        var named = CliTypeIdentity.Named(new("fixture"), "Fixture", "Choice", isValueType: true);
        var stored = named.WithStackStorageType(CliTypeIdentity.Primitive("u1", CliValueKind.I4));
        var other = CliTypeIdentity.Named(new("fixture"), "Fixture", "Else", isValueType: true);
        CliTypeIdentity? none = null;

        Assert.NotSame(named, stored);
        Assert.True(named == stored);
        Assert.False(named != stored);
        Assert.False(named == other);
        Assert.True(named != other);
        Assert.True(none == null);
        Assert.False(none == named);
        Assert.True(named != none);
    }

    [Theory]
    [MemberData(nameof(PrimitiveFacades))]
    public void NamedCanonicalizesCliPrimitiveFacades(
        string name,
        CliValueKind expectedStackKind,
        bool isValueType)
    {
        var identity = CliTypeIdentity.Named(CoreLibrary, "System", name, isValueType);

        Assert.Equal(expectedStackKind, identity.StackKind);
        Assert.Equal(expectedStackKind != CliValueKind.Void, identity.HasRuntimeStorage);
        Assert.Equal(isValueType, identity.IsValueType);
    }

    [Fact]
    public void NamedPreservesUnknownNamedTypeDefaults()
    {
        var reference = CliTypeIdentity.Named(CoreLibrary, "Example", "Reference", false);
        var value = CliTypeIdentity.Named(CoreLibrary, "Example", "Value", true);

        Assert.Equal(CliTypeShape.Named, reference.Shape);
        Assert.Equal(CliValueKind.ManagedReference, reference.StackKind);
        Assert.Equal(CliTypeShape.Named, value.Shape);
        Assert.Equal(CliValueKind.ValueType, value.StackKind);
    }

    [Fact]
    public void NamedAcceptsCompatibleExplicitStackKinds()
    {
        var canonicalPrimitive = CliTypeIdentity.Named(
            CoreLibrary,
            "System",
            "IntPtr",
            true,
            CliValueKind.NativeInt);
        var canonicalNamed = CliTypeIdentity.Named(
            CoreLibrary,
            "System",
            "RuntimeMethodHandle",
            true,
            CliValueKind.NativeInt);
        var enumLike = CliTypeIdentity.Named(
            CoreLibrary,
            "Example",
            "Number",
            true,
            CliValueKind.I4);
        var reference = CliTypeIdentity.Named(
            CoreLibrary,
            "Example",
            "Reference",
            false,
            CliValueKind.ManagedReference);

        Assert.Equal(CliValueKind.NativeInt, canonicalPrimitive.StackKind);
        Assert.Equal(CliValueKind.NativeInt, canonicalNamed.StackKind);
        Assert.Equal(CliValueKind.I4, enumLike.StackKind);
        Assert.Equal(CliValueKind.ManagedReference, reference.StackKind);
    }

    [Theory]
    [InlineData("System", "IntPtr", true, CliValueKind.ValueType)]
    [InlineData("System", "RuntimeTypeHandle", true, CliValueKind.ValueType)]
    [InlineData("System", "RuntimeMethodHandle", true, CliValueKind.ValueType)]
    [InlineData("System", "RuntimeFieldHandle", true, CliValueKind.I4)]
    [InlineData("Example", "Reference", false, CliValueKind.I4)]
    [InlineData("Example", "Value", true, CliValueKind.Void)]
    [InlineData("Example", "Value", true, CliValueKind.ManagedReference)]
    [InlineData("Example", "Value", true, CliValueKind.ManagedAddress)]
    [InlineData("Example", "Value", true, CliValueKind.Unknown)]
    public void NamedRejectsIncompatibleExplicitStackKinds(
        string @namespace,
        string name,
        bool isValueType,
        CliValueKind stackKind)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CliTypeIdentity.Named(CoreLibrary, @namespace, name, isValueType, stackKind));

        Assert.Equal("stackKind", error.ParamName);
    }

    [Fact]
    public void FromDefinitionCanonicalizesPrimitiveAndEnumStorage()
    {
        var pointer = new TypeDefinitionModel(
            new EntityKey(CoreLibrary, 1),
            "System",
            "IntPtr",
            true,
            [],
            []);
        var enumType = new TypeDefinitionModel(
            new EntityKey(CoreLibrary, 2),
            "Example",
            "Number",
            true,
            [],
            [])
        {
            IsEnum = true,
            EnumUnderlyingType = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4, true),
        };

        var pointerIdentity = CliTypeIdentity.FromDefinition(pointer);
        var enumIdentity = CliTypeIdentity.FromDefinition(enumType);

        Assert.Equal(CliValueKind.NativeInt, pointerIdentity.StackKind);
        Assert.Equal(CliValueKind.I4, enumIdentity.StackKind);
        Assert.Equal(enumType.EnumUnderlyingType, enumIdentity.StackStorageType);
    }

    [Fact]
    public void FromDefinitionRejectsMissingDefinition()
    {
        Assert.Throws<ArgumentNullException>(() => CliTypeIdentity.FromDefinition(null!));
    }

    [Fact]
    public void AStackKindsOwnIdentityHasThatKind() =>
        Assert.All(Enum.GetValues<CliValueKind>(), static kind => Assert.Equal(kind, CliTypeIdentity.FromStackKind(kind).StackKind));

    [Fact]
    public void ScopedGenericParametersPreserveShapeAndOwnerIdentity()
    {
        var first = CliTypeIdentity.ScopedGenericParameter("first", false, 0);
        var second = CliTypeIdentity.ScopedGenericParameter("second", false, 0);
        var method = CliTypeIdentity.ScopedGenericParameter("first", true, 1);

        Assert.Equal(CliTypeShape.GenericTypeParameter, first.Shape);
        Assert.Equal(0, first.GenericParameterIndex);
        Assert.True(first.ContainsGenericParameters);
        Assert.NotEqual(first, second);
        Assert.Equal(CliTypeShape.GenericMethodParameter, method.Shape);
        Assert.Equal(1, method.GenericParameterIndex);
    }

    [Fact]
    public void ScopedGenericParametersValidateTheirScopeAndIndex()
    {
        Assert.Throws<ArgumentException>(() =>
            CliTypeIdentity.ScopedGenericParameter("", false, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CliTypeIdentity.ScopedGenericParameter("owner", false, -1));
    }

    // Each maker of an identity from another. Two calls with equal inputs must give one object: an instantiation is found by its
    // arguments' references, so one made of a new object each time would be another entry, kept for the life of the process.
    public static TheoryData<string> Makers => [.. Made.Keys];

    private static readonly Dictionary<string, Func<CliTypeIdentity, CliTypeIdentity>> Made = new()
    {
        ["array"] = CliTypeIdentity.SzArray,
        ["array of rank one"] = static type => CliTypeIdentity.Array(type, 1),
        ["array of rank two"] = static type => CliTypeIdentity.Array(type, 2),
        ["by reference"] = CliTypeIdentity.ManagedByReference,
        ["pointer"] = CliTypeIdentity.UnmanagedPointer,
        ["required modifier"] = static type => CliTypeIdentity.Modified(type, Modifier, isRequired: true),
        ["optional modifier"] = static type => CliTypeIdentity.Modified(type, Modifier, isRequired: false),
        ["another modifier"] = static type => CliTypeIdentity.Modified(type, CliTypeIdentity.SzArray(Modifier), isRequired: false),
        ["stack kind"] = static type => type.WithStackKind(CliValueKind.I4),
        ["another stack kind"] = static type => type.WithStackKind(CliValueKind.F8),
        ["storage"] = static type => type.WithStackStorageType(CliTypeIdentity.Primitive("u2", CliValueKind.I4)),
        ["another storage"] = static type => type.WithStackStorageType(CliTypeIdentity.Primitive("i8", CliValueKind.I8)),
    };

    private static CliTypeIdentity Modifier => CliTypeIdentity.Named(CoreLibrary, "Example", "Modifier", false);

    [Fact]
    public void AFunctionPointerIsMadeOnceForItsSignature()
    {
        var type = CliTypeIdentity.Named(CoreLibrary, "Example", "Element", true);
        CliTypeIdentity Make(CliTypeIdentity parameter) => CliTypeIdentity.FunctionPointer(new(9, 0, 1, new(type, [parameter])));

        Assert.Same(Make(type), Make(type));
        Assert.Same(Make(type), Make(CliTypeIdentity.GenericParameter(method: false, 0)).Substitute([type]));
        Assert.NotSame(Make(type), Make(type.WithStackKind(CliValueKind.I4)));
    }

    [Theory]
    [MemberData(nameof(Makers))]
    public void AnIdentityMadeFromAnotherIsMadeOnce(string maker)
    {
        var type = CliTypeIdentity.Named(CoreLibrary, "Example", "Element", true);
        var list = CliTypeIdentity.Named(CoreLibrary, "Example", "List`1", false);

        var made = Made[maker](type);

        Assert.Same(made, Made[maker](type));
        Assert.Same(CliTypeIdentity.GenericInstantiation(list, [made]), CliTypeIdentity.GenericInstantiation(list, [Made[maker](type)]));
        Assert.All(Made.Where(other => other.Key != maker), other => Assert.NotSame(made, other.Value(type)));
    }

    [Theory]
    [InlineData(false, 0, "!0")]
    [InlineData(false, 3, "!3")]
    [InlineData(true, 0, "!!0")]
    [InlineData(true, 3, "!!3")]
    public void AGenericParameterIsMadeOnce(bool method, int index, string name)
    {
        var parameter = CliTypeIdentity.GenericParameter(method, index);

        Assert.Same(parameter, CliTypeIdentity.GenericParameter(method, index));
        Assert.Equal(name, parameter.CanonicalName);
        Assert.Equal(index, parameter.GenericParameterIndex);
        Assert.Equal(method ? CliTypeShape.GenericMethodParameter : CliTypeShape.GenericTypeParameter, parameter.Shape);
    }

    [Fact]
    public void AGenericParameterHasNoNegativeIndex() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CliTypeIdentity.GenericParameter(method: false, -1));

    [Fact]
    public void AVariantThatChangesNothingIsTheTypeItself()
    {
        var type = CliTypeIdentity.Named(CoreLibrary, "Example", "Element", true);
        var storage = CliTypeIdentity.Primitive("u2", CliValueKind.I4);
        var stored = type.WithStackStorageType(storage);

        Assert.Same(type, type.WithStackKind(CliValueKind.ValueType));
        Assert.Same(stored, stored.WithStackStorageType(storage));
        // Storage another stack kind overrides is a change.
        var overridden = stored.WithStackKind(CliValueKind.I8);
        Assert.Equal(CliValueKind.I4, overridden.WithStackStorageType(storage).StackKind);
    }

    // Threads that make the same identity at once all get the one that was kept.
    [Fact]
    public async Task ThreadsThatMakeAnIdentityAtOnceShareIt()
    {
        const int Threads = 4;
        const int Types = 2000;
        var made = new CliTypeIdentity[Threads, Types];
        using var together = new Barrier(Threads);

        var threads = Enumerable.Range(0, Threads).Select(thread => Task.Factory.StartNew(() =>
        {
            for (var index = 0; index < Types; index++)
            {
                var type = CliTypeIdentity.Named(CoreLibrary, "Race", $"Element{index}", true);
                Assert.True(together.SignalAndWait(TimeSpan.FromMinutes(10)));
                made[thread, index] = CliTypeIdentity.SzArray(type);
            }
        }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default));
        await Task.WhenAll(threads);

        for (var index = 0; index < Types; index++)
            for (var thread = 1; thread < Threads; thread++)
                Assert.Same(made[0, index], made[thread, index]);
    }
}
