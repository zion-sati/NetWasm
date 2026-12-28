// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors;

public sealed class UnsafeAccessorTargetResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Accessors");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Test", "Owner", false);
    private static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity ObjectType = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity TypeVariable = CliTypeIdentity.GenericParameter(false, 0);
    private static readonly CliTypeIdentity MethodVariable = CliTypeIdentity.GenericParameter(true, 0);

    [Theory]
    [InlineData("malformed")]
    [InlineData("instance-declaration")]
    [InlineData("unknown-kind")]
    [InlineData("constructor-void")]
    [InlineData("constructor-byref")]
    [InlineData("constructor-name")]
    [InlineData("missing-owner")]
    [InlineData("field-arity")]
    [InlineData("field-value-return")]
    [InlineData("type-variable-owner")]
    [InlineData("method-variable-owner")]
    [InlineData("nested-byref-owner")]
    [InlineData("pointer-owner")]
    [InlineData("void-owner")]
    [InlineData("value-method-receiver")]
    [InlineData("value-field-receiver")]
    public void InvalidDeclarationsBindBadImageFormatWithoutSelectingAMember(string shape)
    {
        var fixture = new Fixture();
        var accessor = fixture.Accessor();
        switch (shape)
        {
            case "malformed": accessor = Change(accessor, accessor.Definition.UnsafeAccessor! with { IsMalformed = true }); break;
            case "instance-declaration": accessor = accessor with { Definition = accessor.Definition with { IsStatic = false } }; break;
            case "unknown-kind": accessor = Change(accessor, accessor.Definition.UnsafeAccessor! with { Kind = 99 }); break;
            case "constructor-void": accessor = fixture.Accessor(UnsafeAccessorMemberKind.Constructor); fixture.Signature = Signature(Void); break;
            case "constructor-byref": accessor = fixture.Accessor(UnsafeAccessorMemberKind.Constructor); fixture.Signature = Signature(CliTypeIdentity.ManagedByReference(Owner)); break;
            case "constructor-name": accessor = Change(fixture.Accessor(UnsafeAccessorMemberKind.Constructor), new(0, ".ctor", true, false)); fixture.Signature = Signature(Owner); break;
            case "missing-owner": fixture.Signature = Signature(Void); break;
            case "field-arity": accessor = fixture.Accessor(UnsafeAccessorMemberKind.Field); fixture.Signature = Signature(CliTypeIdentity.ManagedByReference(Integer), Owner, Integer); break;
            case "field-value-return": accessor = fixture.Accessor(UnsafeAccessorMemberKind.Field); fixture.Signature = Signature(Integer, Owner); break;
            case "type-variable-owner": fixture.Signature = Signature(Void, TypeVariable); break;
            case "method-variable-owner": fixture.Signature = Signature(Void, MethodVariable); break;
            case "nested-byref-owner": fixture.Signature = Signature(Void, CliTypeIdentity.ManagedByReference(CliTypeIdentity.ManagedByReference(Owner))); break;
            case "pointer-owner": fixture.Signature = Signature(Void, CliTypeIdentity.UnmanagedPointer(Owner)); break;
            case "void-owner": fixture.Signature = Signature(Void, Void); break;
            case "value-method-receiver": fixture.OwnerDefinition = fixture.OwnerDefinition with { IsValueType = true }; break;
            case "value-field-receiver": fixture.OwnerDefinition = fixture.OwnerDefinition with { IsValueType = true }; accessor = fixture.Accessor(UnsafeAccessorMemberKind.Field); fixture.Signature = Signature(CliTypeIdentity.ManagedByReference(Integer), Owner); break;
        }
        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(accessor));
        Assert.Equal("System.BadImageFormatException", failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Equal(".ctor", failure.ExceptionConstructor.Definition.Name);
        Assert.Empty(failure.ExceptionConstructor.MethodArguments);
        Assert.Empty(fixture.Requests);
        Assert.Equal(0, fixture.StackResolutions);
        Assert.Null(failure.Asked);
    }

    // An array introduces no method or field the CLR's accessor finds, whatever the receiver's form.
    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Method, false, "System.MissingMethodException")]
    [InlineData(UnsafeAccessorMemberKind.StaticMethod, false, "System.MissingMethodException")]
    [InlineData(UnsafeAccessorMemberKind.Method, true, "System.MissingMethodException")]
    [InlineData(UnsafeAccessorMemberKind.Field, false, "System.MissingFieldException")]
    [InlineData(UnsafeAccessorMemberKind.Field, true, "System.MissingFieldException")]
    [InlineData(UnsafeAccessorMemberKind.StaticField, false, "System.MissingFieldException")]
    public void ArraysHaveNoMembersToFind(UnsafeAccessorMemberKind kind, bool byReference, string exception)
    {
        foreach (var array in new[] { CliTypeIdentity.SzArray(Owner), CliTypeIdentity.Array(Owner, 2) })
        {
            var fixture = new Fixture();
            var receiver = byReference ? CliTypeIdentity.ManagedByReference(array) : array;
            fixture.Signature = kind is UnsafeAccessorMemberKind.Field or UnsafeAccessorMemberKind.StaticField
                ? Signature(CliTypeIdentity.ManagedByReference(Integer), receiver)
                : Signature(Integer, receiver, Integer);
            var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(fixture.Accessor(kind)));
            Assert.Equal(exception, failure.ExceptionConstructor.DeclaringType.FullName);
            Assert.Empty(fixture.Requests);
            Assert.Null(fixture.ResolvedOwner);
        }
    }

    // The runtime gives each array type its constructors: an int32 length for each single-dimensional level down a
    // jagged array from the first, or each dimension's length, or its lower bound and length, for a multidimensional one.
    [Theory]
    [InlineData("sz", 1, true)]
    [InlineData("sz", 0, false)]
    [InlineData("sz", 2, false)]
    [InlineData("sz-sz", 2, true)]
    [InlineData("sz-sz", 3, false)]
    [InlineData("sz-sz-sz", 3, true)]
    [InlineData("sz-md2", 1, true)]
    [InlineData("sz-md2", 2, false)]
    [InlineData("sz-sz-md2", 2, true)]
    [InlineData("sz-sz-md2", 3, false)]
    [InlineData("md2", 2, true)]
    [InlineData("md2", 4, true)]
    [InlineData("md2", 3, false)]
    [InlineData("md2", 1, false)]
    [InlineData("md2-sz", 4, true)]
    [InlineData("md2-sz", 5, false)]
    [InlineData("md1", 1, true)]
    [InlineData("md1", 2, true)]
    [InlineData("md3", 6, true)]
    [InlineData("md3", 4, false)]
    public void ArrayConstructorsTakeTheRuntimesLengths(string shape, int arguments, bool binds)
    {
        var array = shape switch
        {
            "sz" => CliTypeIdentity.SzArray(Integer),
            "sz-sz" => CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(Integer)),
            "sz-sz-sz" => CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(Integer))),
            "sz-md2" => CliTypeIdentity.SzArray(CliTypeIdentity.Array(Integer, 2)),
            "sz-sz-md2" => CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(CliTypeIdentity.Array(Integer, 2))),
            "md2" => CliTypeIdentity.Array(Integer, 2),
            "md2-sz" => CliTypeIdentity.Array(CliTypeIdentity.SzArray(Integer), 2),
            "md1" => CliTypeIdentity.Array(Integer, 1),
            _ => CliTypeIdentity.Array(Integer, int.Parse(shape[2..], System.Globalization.CultureInfo.InvariantCulture)),
        };
        var fixture = new Fixture { IncludeExceptionDecoys = true };
        fixture.Signature = Signature(array, [.. Enumerable.Repeat(Integer, arguments)]);
        var binding = fixture.Create().Resolve(fixture.Accessor(UnsafeAccessorMemberKind.Constructor));
        if (binds)
        {
            Assert.Equal(new UnsafeAccessorBinding.ArrayConstructor(array, arguments), binding);
            Assert.Equal(1, fixture.StackResolutions);
        }
        else
        {
            Assert.Equal("System.MissingMethodException",
                Assert.IsType<UnsafeAccessorBinding.Failure>(binding).ExceptionConstructor.DeclaringType.FullName);
        }
        Assert.Empty(fixture.Requests);
    }

    // Each length is an int32 exactly; the array is closed over the accessor's type arguments.
    [Fact]
    public void ArrayConstructorLengthsAreInt32AndTheArrayIsClosed()
    {
        foreach (var length in new[]
        {
            CliTypeIdentity.FromStackKind(CliValueKind.I8), CliTypeIdentity.Primitive("u4", CliValueKind.I4),
            CliTypeIdentity.ManagedByReference(Integer), ObjectType,
        })
        {
            var fixture = new Fixture();
            fixture.Signature = Signature(CliTypeIdentity.SzArray(Integer), length);
            Assert.Equal("System.MissingMethodException", Assert.IsType<UnsafeAccessorBinding.Failure>(
                fixture.Create().Resolve(fixture.Accessor(UnsafeAccessorMemberKind.Constructor))).ExceptionConstructor.DeclaringType.FullName);
        }

        var generic = new Fixture();
        generic.Signature = Signature(CliTypeIdentity.SzArray(TypeVariable), Integer);
        var accessor = generic.Accessor(UnsafeAccessorMemberKind.Constructor);
        accessor = accessor with { DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [ObjectType]) };
        Assert.Equal(new UnsafeAccessorBinding.ArrayConstructor(CliTypeIdentity.SzArray(ObjectType), 1),
            generic.Create().Resolve(accessor));
    }

    [Theory]
    [InlineData(false, null, "Access")]
    [InlineData(true, null, "")]
    [InlineData(true, "", "")]
    [InlineData(true, "Target", "Target")]
    public void NamesDistinguishOmissionFromExplicitNullOrEmpty(bool specified, string? name, string expected)
    {
        var fixture = new Fixture();
        var accessor = Change(fixture.Accessor(), new(1, name, specified, false));
        Assert.Equal(new(MemberLookupKind.Method, expected), fixture.Create().Resolve(accessor).Asked);
        Assert.Equal(expected, Assert.Single(fixture.Requests).Name);
    }

    [Theory]
    [InlineData((int)UnsafeAccessorFailure.MissingMethod, "System.MissingMethodException")]
    [InlineData((int)UnsafeAccessorFailure.MissingField, "System.MissingFieldException")]
    [InlineData((int)UnsafeAccessorFailure.AmbiguousMatch, "System.Reflection.AmbiguousMatchException")]
    [InlineData((int)UnsafeAccessorFailure.InvalidProgram, "System.InvalidProgramException")]
    public void MemberFailuresBindOnlyTheirRequestedExceptionConstructor(int kind, string name)
    {
        var fixture = new Fixture { Match = new UnsafeAccessorMemberMatch.Failure((UnsafeAccessorFailure)kind) };
        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(fixture.Accessor()));
        Assert.Equal(name, failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Equal(name, Assert.Single(fixture.ExceptionNames));
        Assert.Equal(0, fixture.StackResolutions);
        Assert.Equal(new(MemberLookupKind.Method, "Access"), failure.Asked);
    }

    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Method)]
    [InlineData(UnsafeAccessorMemberKind.StaticMethod)]
    [InlineData(UnsafeAccessorMemberKind.Constructor)]
    public void ClosedMethodsSubstituteOwnerAndMethodArgumentsAfterTypicalMemberSelection(UnsafeAccessorMemberKind kind)
    {
        var fixture = new Fixture();
        var genericOwner = CliTypeIdentity.GenericInstantiation(Owner, [TypeVariable]);
        fixture.Signature = kind == UnsafeAccessorMemberKind.Constructor ? Signature(genericOwner, TypeVariable) : Signature(TypeVariable, genericOwner, MethodVariable);
        var target = fixture.Target with
        {
            IsStatic = kind == UnsafeAccessorMemberKind.StaticMethod,
            GenericArity = kind == UnsafeAccessorMemberKind.Constructor ? 0 : 1,
            Signature = new(kind == UnsafeAccessorMemberKind.Constructor ? Void : TypeVariable,
                [kind == UnsafeAccessorMemberKind.Constructor ? TypeVariable : MethodVariable])
        };
        fixture.Match = new UnsafeAccessorMemberMatch.Method(target);
        var accessor = fixture.Accessor(kind) with
        {
            DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [Integer]),
            MethodArguments = kind == UnsafeAccessorMemberKind.Constructor ? [] : [Owner]
        };
        var binding = fixture.Create().Resolve(accessor);
        var instance = kind == UnsafeAccessorMemberKind.Constructor
            ? Assert.IsType<UnsafeAccessorBinding.Constructor>(binding).Target
            : Assert.IsType<UnsafeAccessorBinding.Method>(binding).Target;
        Assert.Equal(Integer, Assert.Single(instance.DeclaringType.TypeArguments));
        if (kind == UnsafeAccessorMemberKind.Constructor) Assert.Empty(instance.MethodArguments);
        else Assert.Equal(Owner, Assert.Single(instance.MethodArguments));
        Assert.Equal(kind == UnsafeAccessorMemberKind.Constructor ? Integer : Owner, Assert.Single(instance.Signature.ParameterSignatureTypes));
        Assert.Equal(kind == UnsafeAccessorMemberKind.Constructor ? Void : Integer, instance.Signature.ReturnSignatureType);
        var request = Assert.Single(fixture.Requests);
        Assert.Same(fixture.Signature.ReturnType, request.Signature.ReturnType);
        Assert.Equal(kind, request.Kind);
        Assert.Equal(kind == UnsafeAccessorMemberKind.Constructor ? ".ctor" : "Access", request.Name);
        Assert.Equal(new(MemberLookupKind.Method, request.Name), binding.Asked);
        Assert.Empty(fixture.ExceptionNames);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FieldsUseClosedOwnerArgumentsAndTheirOwnDeclarationSignature(bool isStatic)
    {
        var fixture = new Fixture();
        fixture.Signature = Signature(CliTypeIdentity.ManagedByReference(TypeVariable), CliTypeIdentity.GenericInstantiation(Owner, [TypeVariable]));
        var field = new FieldDefinitionModel(new(Assembly, 0x04000001), fixture.OwnerDefinition.Key, "Field", TypeVariable, isStatic);
        fixture.Match = new UnsafeAccessorMemberMatch.Field(field);
        var accessor = fixture.Accessor(isStatic ? UnsafeAccessorMemberKind.StaticField : UnsafeAccessorMemberKind.Field) with
        { DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [Integer]) };
        var binding = Assert.IsType<UnsafeAccessorBinding.Field>(fixture.Create().Resolve(accessor));
        Assert.Equal(Integer, binding.Target.FieldType);
        Assert.Equal(Integer, Assert.Single(binding.Target.DeclaringType.TypeArguments));
        Assert.Same(field, binding.Target.Definition);
        Assert.Equal(new(MemberLookupKind.Field, "Access"), binding.Asked);
    }

    [Fact]
    public void ModifiedByrefValueReceiverKeepsTheUnmodifiedOwnerForBinding()
    {
        var fixture = new Fixture { OwnerDefinition = new(new(Assembly, 0x02000001), "Test", "Owner", true, [], []) };
        fixture.Signature = Signature(Void, CliTypeIdentity.Modified(CliTypeIdentity.ManagedByReference(CliTypeIdentity.Modified(Owner, Owner, true)), Owner, false));
        Assert.IsType<UnsafeAccessorBinding.Method>(fixture.Create().Resolve(fixture.Accessor()));
        Assert.Equal(Owner, fixture.ResolvedOwner);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("replaced")]
    public void RegistryRequiresExactlyEveryDeclaredKind(string shape)
    {
        var fixture = new Fixture();
        var registry = fixture.Registry;
        if (shape != "extra") registry = registry.Remove(UnsafeAccessorMemberKind.Field);
        if (shape != "missing") registry = registry.Add((UnsafeAccessorMemberKind)99, fixture);
        Assert.Throws<ArgumentException>(() => fixture.Create(registry));
    }

    [Fact]
    public void NullAndUnannotatedMethodsFailBeforeMetadataWork()
    {
        var fixture = new Fixture();
        var resolver = fixture.Create();
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!));
        var accessor = fixture.Accessor();
        Assert.Throws<ArgumentException>(() => resolver.Resolve(accessor with { Definition = accessor.Definition with { UnsafeAccessor = null } }));
        Assert.Empty(fixture.Requests);
    }

    // An UnsafeAccessorTypeAttribute position is declared object and stands for the type it names, so the
    // member is matched against that type: here the owner a static method accessor passes first.
    [Fact]
    public void TranslatedParametersAreMatchedAsTheTypeTheyName()
    {
        var fixture = new Fixture { Signature = Signature(Void, ObjectType, ObjectType) };
        fixture.NamedTypes["Test.Owner, Accessors"] = fixture.OwnerDefinition;
        var accessor = Change(fixture.Accessor(UnsafeAccessorMemberKind.StaticMethod),
            new((int)UnsafeAccessorMemberKind.StaticMethod, null, false, false, new([null, "Test.Owner, Accessors"])));

        Assert.IsType<UnsafeAccessorBinding.Method>(fixture.Create().Resolve(accessor));

        var request = Assert.Single(fixture.Requests);
        Assert.Equal(CliTypeIdentity.FromDefinition(fixture.OwnerDefinition), request.Signature.ParameterTypes[0]);
        Assert.Equal(ObjectType, request.Signature.ParameterTypes[1]);
        Assert.Equal(new[] { ("Test.Owner, Accessors", Assembly) }, fixture.TypeNameRequests);
    }

    [Fact]
    public void TranslatedReturnValuesAreMatchedAsTheTypeTheyName()
    {
        var fixture = new Fixture { Signature = Signature(ObjectType) };
        fixture.NamedTypes["Test.Owner, Accessors"] = fixture.OwnerDefinition;
        var accessor = Change(fixture.Accessor(UnsafeAccessorMemberKind.Constructor),
            new((int)UnsafeAccessorMemberKind.Constructor, null, false, false, new(["Test.Owner, Accessors"])));

        Assert.IsType<UnsafeAccessorBinding.Constructor>(fixture.Create().Resolve(accessor));

        Assert.Equal(CliTypeIdentity.FromDefinition(fixture.OwnerDefinition), Assert.Single(fixture.Requests).Signature.ReturnType);
    }

    // The CLR fails to load a type the attribute names but the program does not define when the accessor runs.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UndefinedTranslatedTypesBindTypeLoadFailures(bool returnValue)
    {
        var fixture = new Fixture { Signature = returnValue ? Signature(ObjectType) : Signature(Void, ObjectType) };
        var kind = returnValue ? UnsafeAccessorMemberKind.Constructor : UnsafeAccessorMemberKind.StaticMethod;
        var accessor = Change(fixture.Accessor(kind),
            new((int)kind, null, false, false, new(returnValue ? ["Missing.Type"] : [null, "Missing.Type"])));

        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(accessor));

        Assert.Equal("System.TypeLoadException", failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Empty(fixture.Requests);
    }

    // The CLR reads each name in sequence order before looking for the member (unsafeaccessors.cpp,
    // ProcessUnsafeAccessorTypeAttributes): a blob it cannot read fails there, with the COMException its HRESULT maps
    // to or an OverflowException, unless an earlier position already failed.
    [Theory]
    [InlineData("blob", "System.Runtime.InteropServices.COMException")]
    [InlineData("overflow", "System.OverflowException")]
    [InlineData("blob-on-return", "System.Runtime.InteropServices.COMException")]
    [InlineData("blob-beyond-the-signature", "System.Runtime.InteropServices.COMException")]
    [InlineData("missing-before-blob", "System.TypeLoadException")]
    [InlineData("blob-before-missing", "System.Runtime.InteropServices.COMException")]
    [InlineData("value-type-before-blob", "System.NotSupportedException")]
    [InlineData("blob-before-value-type", "System.Runtime.InteropServices.COMException")]
    [InlineData("unknown-assembly", "System.IO.FileNotFoundException")]
    public void UnreadableAndUnloadableNamesFailInSequenceOrder(string shape, string exception)
    {
        var fixture = new Fixture { IncludeExceptionDecoys = true };
        fixture.NamedResults["Value"] = new(CliTypeIdentity.Named(Assembly, "Test", "Value", true));
        fixture.NamedResults["Elsewhere"] = UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.FileNotFound);
        var blob = UnsafeAccessorTypeNameError.InvalidBlob;
        (string?[] Names, UnsafeAccessorUnreadableTypeName[] Unreadable) declared = shape switch
        {
            "blob" => ([], [new(2, blob)]),
            "overflow" => ([], [new(2, UnsafeAccessorTypeNameError.Overflow)]),
            "blob-on-return" => ([null, null, "Missing"], [new(0, blob)]),
            "blob-beyond-the-signature" => ([], [new(5, blob)]),
            "missing-before-blob" => ([null, null, "Missing"], [new(3, blob)]),
            "blob-before-missing" => ([null, null, null, "Missing"], [new(2, blob)]),
            "value-type-before-blob" => ([null, null, "Value"], [new(3, blob)]),
            "blob-before-value-type" => ([null, null, null, "Value"], [new(2, blob)]),
            _ => ([null, null, "Elsewhere"], []),
        };
        fixture.Signature = Signature(ObjectType, Owner, ObjectType, ObjectType);
        var accessor = Change(fixture.Accessor(), new((int)UnsafeAccessorMemberKind.Method, null, false, false,
            new([.. declared.Names]) { UnreadableNames = [.. declared.Unreadable] }));

        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(accessor));

        Assert.Equal(exception, failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Empty(fixture.Requests);
        if (exception.EndsWith("COMException", StringComparison.Ordinal))
        {
            Assert.Equal([CliValueKind.ManagedReference, CliValueKind.I4], failure.ExceptionConstructor.Signature.ParameterTypes);
            Assert.Equal([new CilOperand.UserString("Known custom attribute blob has bad format. (0x801311C2)"),
                new CilOperand.ConstantI4(unchecked((int)0x801311C2))], failure.Arguments);
        }
        else
        {
            Assert.Empty(failure.ExceptionConstructor.Signature.ParameterTypes);
            Assert.Empty(failure.Arguments);
        }
    }

    // The CLR fails at the call where a name does not fit its position (unsafeaccessors.cpp): first, in sequence order,
    // a name that does not load, a value type or a position past the signature; then a byref return or a declared type
    // other than the one the name's shape requires. None looks for the member.
    [Theory]
    [InlineData("value-type", "System.NotSupportedException")]
    [InlineData("not-object", "System.BadImageFormatException")]
    [InlineData("byref-name-on-object", "System.BadImageFormatException")]
    [InlineData("plain-name-on-byref", "System.BadImageFormatException")]
    [InlineData("byref-name-on-byref-integer", "System.BadImageFormatException")]
    [InlineData("pointer-name-on-object", "System.BadImageFormatException")]
    [InlineData("pointer-name-on-integer-pointer", "System.BadImageFormatException")]
    [InlineData("byref-return", "System.NotSupportedException")]
    [InlineData("byref-name-on-plain-return", "System.BadImageFormatException")]
    [InlineData("beyond-the-signature", "System.BadImageFormatException")]
    [InlineData("invalid-name", "System.ArgumentException")]
    [InlineData("value-type-before-missing", "System.NotSupportedException")]
    [InlineData("missing-before-value-type", "System.TypeLoadException")]
    [InlineData("value-type-before-mismatch", "System.NotSupportedException")]
    public void TranslationsThatDoNotFitTheirPositionFailAtTheCall(string shape, string exception)
    {
        var fixture = new Fixture();
        var owner = CliTypeIdentity.FromDefinition(fixture.OwnerDefinition);
        fixture.NamedTypes["Test.Owner"] = fixture.OwnerDefinition;
        fixture.NamedResults["Value"] = new(CliTypeIdentity.Named(Assembly, "Test", "Value", true));
        fixture.NamedResults["Owner&"] = new(CliTypeIdentity.ManagedByReference(owner));
        fixture.NamedResults["Owner*"] = new(CliTypeIdentity.UnmanagedPointer(owner));
        fixture.NamedResults["Invalid["] = UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.Argument);
        var byRefObject = CliTypeIdentity.ManagedByReference(ObjectType);
        (CliTypeIdentity Return, CliTypeIdentity[] Parameters, string?[] Names) declared = shape switch
        {
            "value-type" => (Void, [Owner, ObjectType], [null, null, "Value"]),
            "not-object" => (Void, [Owner, Integer], [null, null, "Test.Owner"]),
            "byref-name-on-object" => (Void, [Owner, ObjectType], [null, null, "Owner&"]),
            "plain-name-on-byref" => (Void, [Owner, byRefObject], [null, null, "Test.Owner"]),
            "byref-name-on-byref-integer" => (Void, [Owner, CliTypeIdentity.ManagedByReference(Integer)], [null, null, "Owner&"]),
            "pointer-name-on-object" => (Void, [Owner, ObjectType], [null, null, "Owner*"]),
            "pointer-name-on-integer-pointer" => (Void, [Owner, CliTypeIdentity.UnmanagedPointer(Integer)], [null, null, "Owner*"]),
            "byref-return" => (byRefObject, [Owner], ["Test.Owner"]),
            "byref-name-on-plain-return" => (ObjectType, [Owner], ["Owner&"]),
            "beyond-the-signature" => (Void, [Owner], [null, null, "Test.Owner"]),
            "invalid-name" => (Void, [Owner, ObjectType], [null, null, "Invalid["]),
            "value-type-before-missing" => (Void, [Owner, ObjectType, ObjectType], [null, null, "Value", "Missing"]),
            "missing-before-value-type" => (Void, [Owner, ObjectType, ObjectType], [null, null, "Missing", "Value"]),
            _ => (Void, [Owner, Integer, ObjectType], [null, null, "Test.Owner", "Value"]),
        };
        fixture.Signature = Signature(declared.Return, declared.Parameters);
        var accessor = Change(fixture.Accessor(),
            new((int)UnsafeAccessorMemberKind.Method, null, false, false, new([.. declared.Names])));

        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(accessor));

        Assert.Equal(exception, failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Empty(fixture.Requests);
    }

    [Fact]
    public void TranslatedByRefsAndPointersAreMatchedAsTheTypeTheyName()
    {
        var fixture = new Fixture();
        var owner = CliTypeIdentity.FromDefinition(fixture.OwnerDefinition);
        fixture.NamedResults["Owner&"] = new(CliTypeIdentity.ManagedByReference(owner));
        fixture.NamedResults["Owner*"] = new(CliTypeIdentity.UnmanagedPointer(owner));
        fixture.Signature = Signature(Void, Owner, CliTypeIdentity.ManagedByReference(ObjectType),
            CliTypeIdentity.UnmanagedPointer(Void));
        var accessor = Change(fixture.Accessor(),
            new((int)UnsafeAccessorMemberKind.Method, null, false, false, new([null, null, "Owner&", "Owner*"])));

        Assert.IsType<UnsafeAccessorBinding.Method>(fixture.Create().Resolve(accessor));

        var request = Assert.Single(fixture.Requests);
        Assert.Equal(CliTypeIdentity.ManagedByReference(owner), request.Signature.ParameterTypes[1]);
        Assert.Equal(CliTypeIdentity.UnmanagedPointer(owner), request.Signature.ParameterTypes[2]);
    }

    // The CLR's accessor stores a translated byref's local back through the caller's byref unless the parameter is
    // marked In, and its JIT rejects that store for a value type once the member is found. A static accessor's owner
    // parameter is not passed, so it is not stored back.
    [Theory]
    [InlineData(false, false, "System.InvalidProgramException")]
    [InlineData(true, false, null)]
    [InlineData(false, true, null)]
    public void ValueTypeByRefsBindInvalidProgramWhereTheyWouldBeStoredBack(bool isIn, bool ownerPosition, string? exception)
    {
        var fixture = new Fixture();
        fixture.NamedResults["Value&"] =
            new(CliTypeIdentity.ManagedByReference(CliTypeIdentity.Named(Assembly, "Test", "Value", true)));
        var byRefObject = CliTypeIdentity.ManagedByReference(ObjectType);
        var kind = ownerPosition ? UnsafeAccessorMemberKind.StaticMethod : UnsafeAccessorMemberKind.Method;
        fixture.Signature = ownerPosition ? Signature(Void, byRefObject) : Signature(Void, Owner, byRefObject);
        var translations = new UnsafeAccessorTypeTranslations(ownerPosition ? [null, "Value&"] : [null, null, "Value&"])
        {
            InParameters = isIn ? [1] : [],
        };
        var accessor = Change(fixture.Accessor(kind), new((int)kind, null, false, false, translations));

        var binding = fixture.Create().Resolve(accessor);

        if (exception is null) Assert.IsType<UnsafeAccessorBinding.Method>(binding);
        else Assert.Equal(exception, Assert.IsType<UnsafeAccessorBinding.Failure>(binding).ExceptionConstructor.DeclaringType.FullName);
        Assert.Single(fixture.Requests);
    }

    // A byref receiver reaches the target as the address of the CLR accessor's local: a class's target receives that
    // address as its object, and a field accessor returns a reference into the local. Desktop has no defined result
    // there (it reads or writes the wrong memory, or crashes), so those throw PlatformNotSupportedException at the call
    // and carry why for NW1025; an In receiver of a value type calls the method on the copy. A value type argument
    // stored back is InvalidProgramException whatever the receiver, as desktop's stub fails before the call runs.
    [Theory]
    [InlineData("class-method-receiver", "undefined")]
    [InlineData("in-class-method-receiver", "undefined")]
    [InlineData("class-field-receiver", "undefined")]
    [InlineData("in-class-field-receiver", "undefined")]
    [InlineData("in-value-field-receiver", "undefined")]
    [InlineData("value-field-receiver", "System.InvalidProgramException")]
    [InlineData("in-value-method-receiver", "binds")]
    [InlineData("class-method-receiver-and-value-ref", "System.InvalidProgramException")]
    [InlineData("in-class-method-receiver-and-value-ref", "System.InvalidProgramException")]
    [InlineData("class-method-receiver-and-value-in", "undefined")]
    public void ByRefReceiversBindOnlyWhereDesktopHasADefinedResult(string shape, string outcome)
    {
        var fixture = new Fixture();
        var valueType = shape.Contains("value-field", StringComparison.Ordinal) ||
            shape.Contains("value-method", StringComparison.Ordinal);
        if (valueType) fixture.OwnerDefinition = fixture.OwnerDefinition with { IsValueType = true };
        fixture.NamedResults["Owner&"] =
            new(CliTypeIdentity.ManagedByReference(CliTypeIdentity.FromDefinition(fixture.OwnerDefinition)));
        var field = shape.Contains("field", StringComparison.Ordinal);
        var kind = field ? UnsafeAccessorMemberKind.Field : UnsafeAccessorMemberKind.Method;
        var byRefObject = CliTypeIdentity.ManagedByReference(ObjectType);
        var argument = shape.Contains("and-value", StringComparison.Ordinal);
        fixture.NamedResults["Value&"] =
            new(CliTypeIdentity.ManagedByReference(CliTypeIdentity.Named(Assembly, "Test", "Value", true)));
        fixture.Signature = field ? Signature(CliTypeIdentity.ManagedByReference(Integer), byRefObject)
            : argument ? Signature(Void, byRefObject, byRefObject) : Signature(Void, byRefObject);
        var translations = new UnsafeAccessorTypeTranslations(argument ? [null, "Owner&", "Value&"] : [null, "Owner&"])
        {
            InParameters = [.. shape.StartsWith("in-", StringComparison.Ordinal) ? [0] : Array.Empty<int>(),
                .. shape.EndsWith("value-in", StringComparison.Ordinal) ? [1] : Array.Empty<int>()],
        };
        var accessor = Change(fixture.Accessor(kind), new((int)kind, null, false, false, translations));

        var binding = fixture.Create().Resolve(accessor);

        switch (outcome)
        {
            case "undefined":
                var undefined = Assert.IsType<UnsafeAccessorBinding.Failure>(binding);
                Assert.Equal("System.PlatformNotSupportedException", undefined.ExceptionConstructor.DeclaringType.FullName);
                Assert.Contains(valueType ? "in receiver of a value type" : "byref receiver of a class",
                    undefined.Undefined, StringComparison.Ordinal);
                break;
            case "binds":
                Assert.IsType<UnsafeAccessorBinding.Method>(binding);
                break;
            default:
                var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(binding);
                Assert.Equal(outcome, failure.ExceptionConstructor.DeclaringType.FullName);
                Assert.Null(failure.Undefined);
                break;
        }
    }

    // Names resolve against the accessor's assembly and the type parameters of its class and of itself.
    [Fact]
    public void NamesResolveInTheAccessorsScope()
    {
        var fixture = new Fixture { Signature = Signature(Void, Owner, ObjectType) };
        fixture.NamedResults["!0"] = new(TypeVariable);
        var accessor = Change(fixture.Accessor(), new((int)UnsafeAccessorMemberKind.Method, null, false, false,
            new([null, null, "!0"])));
        accessor = accessor with
        {
            DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [Integer, ObjectType]),
            Definition = accessor.Definition with { GenericArity = 3 },
        };

        fixture.Create().Resolve(accessor);

        var scope = Assert.Single(fixture.TypeNameScopes);
        Assert.Equal(Assembly, scope.Assembly);
        Assert.Equal(2, scope.TypeArity);
        Assert.Equal(3, scope.MethodArity);
        Assert.Same(accessor.Definition, scope.Accessor);
    }

    // The CLR's accessor looks for a constructor on what a type parameter is instantiated with, through the canonical
    // form reference types share, and finds none; a type parameter owns no method or field, an image it rejects.
    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Constructor, false, "System.MissingMethodException")]
    [InlineData(UnsafeAccessorMemberKind.Constructor, true, "System.MissingMethodException")]
    [InlineData(UnsafeAccessorMemberKind.Method, false, "System.BadImageFormatException")]
    [InlineData(UnsafeAccessorMemberKind.StaticField, true, "System.BadImageFormatException")]
    public void TypeParameterOwnersHaveNoMembers(UnsafeAccessorMemberKind kind, bool method, string exception)
    {
        var fixture = new Fixture();
        var variable = CliTypeIdentity.GenericParameter(method, 0);
        fixture.NamedResults["!0"] = new(variable);
        var field = kind == UnsafeAccessorMemberKind.StaticField;
        fixture.Signature = kind == UnsafeAccessorMemberKind.Constructor ? Signature(ObjectType)
            : field ? Signature(CliTypeIdentity.ManagedByReference(Integer), ObjectType) : Signature(Void, ObjectType);
        var names = kind == UnsafeAccessorMemberKind.Constructor ? new string?[] { "!0" } : [null, "!0"];
        var accessor = Change(fixture.Accessor(kind), new((int)kind, null, false, false, new([.. names])));

        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(accessor));

        Assert.Equal(exception, failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Empty(fixture.Requests);
    }

    // A generic definition named without arguments is instantiated over the accessor's class type parameters; an
    // owner that needs one beyond them is a type the CLR cannot load.
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void OwnersMayUseOnlyTheAccessorsClassTypeParameters(int typeArity, bool fails)
    {
        foreach (var owner in new[]
        {
            CliTypeIdentity.GenericInstantiation(Owner, [CliTypeIdentity.GenericParameter(false, 1)]),
            CliTypeIdentity.GenericInstantiation(Owner, [CliTypeIdentity.GenericInstantiation(Owner,
                [CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(false, 1))])]),
        })
        {
            foreach (var byReference in new[] { false, true })
            {
                var fixture = new Fixture();
                fixture.NamedResults["Generic"] = new(byReference ? CliTypeIdentity.ManagedByReference(owner) : owner);
                fixture.Signature = Signature(Void, byReference ? CliTypeIdentity.ManagedByReference(ObjectType) : ObjectType);
                var accessor = Change(fixture.Accessor(UnsafeAccessorMemberKind.StaticMethod),
                    new((int)UnsafeAccessorMemberKind.StaticMethod, null, false, false, new([null, "Generic"])));
                accessor = accessor with
                {
                    DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [.. Enumerable.Repeat(Integer, typeArity)]),
                };

                var binding = fixture.Create().Resolve(accessor);

                if (fails)
                {
                    Assert.Equal("System.BadImageFormatException",
                        Assert.IsType<UnsafeAccessorBinding.Failure>(binding).ExceptionConstructor.DeclaringType.FullName);
                    Assert.Empty(fixture.Requests);
                }
                else
                {
                    Assert.Single(fixture.Requests);
                }
            }
        }
    }

    // The CLR's accessor checks an argument named by a bare type parameter, or a byref of one, with IL its JIT
    // rejects once the member is found. A type parameter inside a constructed name is checked like any other type.
    [Theory]
    [InlineData("!0", "System.InvalidProgramException")]
    [InlineData("!!0", "System.InvalidProgramException")]
    [InlineData("!0&", "System.InvalidProgramException")]
    [InlineData("!0[]", null)]
    [InlineData("Generic", null)]
    public void ArgumentsNamedByABareTypeParameterAreInvalidPrograms(string name, string? exception)
    {
        var fixture = new Fixture();
        fixture.NamedResults["!0"] = new(TypeVariable);
        fixture.NamedResults["!!0"] = new(MethodVariable);
        fixture.NamedResults["!0&"] = new(CliTypeIdentity.ManagedByReference(TypeVariable));
        fixture.NamedResults["!0[]"] = new(CliTypeIdentity.SzArray(TypeVariable));
        fixture.NamedResults["Generic"] = new(CliTypeIdentity.GenericInstantiation(Owner, [TypeVariable]));
        var byReference = name.EndsWith('&');
        fixture.Signature = Signature(Void, Owner, byReference ? CliTypeIdentity.ManagedByReference(ObjectType) : ObjectType);
        var accessor = Change(fixture.Accessor(), new((int)UnsafeAccessorMemberKind.Method, null, false, false,
            new([null, null, name])));
        accessor = accessor with { DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [Integer]) };

        var binding = fixture.Create().Resolve(accessor);

        Assert.Single(fixture.Requests);
        if (exception is null) Assert.IsType<UnsafeAccessorBinding.Method>(binding);
        else Assert.Equal(exception, Assert.IsType<UnsafeAccessorBinding.Failure>(binding).ExceptionConstructor.DeclaringType.FullName);
    }

    // A return value named by a bare type parameter is returned as the object it is declared: an instantiation that
    // makes it a value type has no defined result on desktop, so the call throws PlatformNotSupportedException and
    // NW1025 says why.
    [Theory]
    [InlineData(UnsafeAccessorMemberKind.Method, "!0", true, true)]
    [InlineData(UnsafeAccessorMemberKind.StaticMethod, "!!0", true, true)]
    [InlineData(UnsafeAccessorMemberKind.Method, "!0", false, false)]
    [InlineData(UnsafeAccessorMemberKind.Method, "Generic", true, false)]
    [InlineData(UnsafeAccessorMemberKind.Method, null, true, false)]
    public void ReturnsNamedByATypeParameterAreUndefinedForValueTypes(UnsafeAccessorMemberKind kind, string? name,
        bool valueType, bool undefined)
    {
        var fixture = new Fixture();
        fixture.NamedResults["!0"] = new(TypeVariable);
        fixture.NamedResults["!!0"] = new(MethodVariable);
        fixture.NamedResults["Generic"] = new(CliTypeIdentity.GenericInstantiation(Owner, [TypeVariable]));
        fixture.Signature = Signature(name is null ? TypeVariable : ObjectType, Owner);
        var accessor = Change(fixture.Accessor(kind), new((int)kind, null, false, false, new([name, null])));
        var argument = valueType ? Integer : ObjectType;
        accessor = accessor with
        {
            DeclaringType = CliTypeIdentity.GenericInstantiation(Owner, [argument]),
            MethodArguments = [argument],
        };

        var binding = fixture.Create().Resolve(accessor);

        Assert.Single(fixture.Requests);
        if (!undefined)
        {
            Assert.IsType<UnsafeAccessorBinding.Method>(binding);
            return;
        }
        var failure = Assert.IsType<UnsafeAccessorBinding.Failure>(binding);
        Assert.Equal("System.PlatformNotSupportedException", failure.ExceptionConstructor.DeclaringType.FullName);
        Assert.Contains("return value names a type parameter", failure.Undefined, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("signatures")]
    [InlineData("definitions")]
    [InlineData("members")]
    [InlineData("owners")]
    [InlineData("translator")]
    [InlineData("arrays")]
    [InlineData("checker")]
    [InlineData("binder")]
    [InlineData("failures")]
    public void MissingCollaboratorsReportTheExactParameter(string parameter)
    {
        var fixture = new Fixture();
        var failures = new UnsafeAccessorFailureBuilder(fixture, fixture);
        var exception = Assert.Throws<ArgumentNullException>(() => new UnsafeAccessorTargetResolver(
            parameter == "signatures" ? null! : fixture,
            parameter == "definitions" ? null! : fixture,
            parameter == "members" ? null! : fixture.Registry,
            parameter == "owners" ? null! : new UnsafeAccessorOwnerReader(),
            parameter == "translator" ? null! : new UnsafeAccessorSignatureTranslator(fixture),
            parameter == "arrays" ? null! : new UnsafeAccessorArrayBinder(fixture, failures),
            parameter == "checker" ? null! : new UnsafeAccessorTranslationChecker(fixture),
            parameter == "binder" ? null! : new UnsafeAccessorMemberBinder(fixture),
            parameter == "failures" ? null! : failures));
        Assert.Equal(parameter, exception.ParamName);
        Assert.Empty(fixture.Requests);
    }

    [Fact]
    public void InvalidMemberResolverResultCannotProduceAnExecutableBinding()
    {
        var fixture = new Fixture { Match = null! };
        Assert.Throws<InvalidOperationException>(() => fixture.Create().Resolve(fixture.Accessor()));
        Assert.Single(fixture.Requests);
        Assert.Empty(fixture.ExceptionNames);
    }

    [Fact]
    public void FailureSelectsTheParameterlessInstanceConstructorAmongOtherMembers()
    {
        var fixture = new Fixture
        {
            Match = new UnsafeAccessorMemberMatch.Failure(UnsafeAccessorFailure.MissingMethod),
            IncludeExceptionDecoys = true,
        };
        var result = Assert.IsType<UnsafeAccessorBinding.Failure>(fixture.Create().Resolve(fixture.Accessor()));
        Assert.Equal("System.MissingMethodException", result.ExceptionConstructor.DeclaringType.FullName);
        Assert.Equal(".ctor", result.ExceptionConstructor.Definition.Name);
        Assert.False(result.ExceptionConstructor.Definition.IsStatic);
        Assert.Empty(result.ExceptionConstructor.Signature.ParameterTypes);
    }

    private static MethodInstanceModel Change(MethodInstanceModel method, UnsafeAccessorDeclaration declaration) => method with { Definition = method.Definition with { UnsafeAccessor = declaration } };
    private static MethodSignature<CliTypeIdentity> Signature(CliTypeIdentity result, params CliTypeIdentity[] parameters) => new(new SignatureHeader(0), result, parameters.Length, 0, [.. parameters]);

    private sealed class Fixture : IUnsafeAccessorSignatureReader, ITypeDefinitionResolver, IUnsafeAccessorMemberResolver,
        ITypeFinder, IMethodRepository, IMetadataStackTypeResolver, IUnsafeAccessorTypeNameResolver
    {
        internal Dictionary<string, TypeDefinitionModel> NamedTypes { get; } = [];
        internal Dictionary<string, UnsafeAccessorNamedType> NamedResults { get; } = [];
        internal List<(string, AssemblyIdentity)> TypeNameRequests { get; } = [];
        internal List<UnsafeAccessorTypeNameScope> TypeNameScopes { get; } = [];
        private readonly Dictionary<EntityKey, MethodDefinitionModel> _exceptionConstructors = [];
        internal TypeDefinitionModel OwnerDefinition { get; set; } = new(new(Assembly, 0x02000001), "Test", "Owner", false, [], []);
        internal MethodDefinitionModel Target { get; } = new(new(Assembly, 0x06000002), new(Assembly, 0x02000001), "Target", false, MethodSignatureModel.Create(CliValueKind.Void), 1);
        internal MethodSignature<CliTypeIdentity> Signature { get; set; } = UnsafeAccessorTargetResolverTests.Signature(Void, Owner);
        internal UnsafeAccessorMemberMatch Match { get; set; }
        internal List<UnsafeAccessorMemberRequest> Requests { get; } = [];
        internal List<string> ExceptionNames { get; } = [];
        internal CliTypeIdentity? ResolvedOwner { get; private set; }
        internal int StackResolutions { get; private set; }
        internal bool IncludeExceptionDecoys { get; init; }
        internal Fixture() => Match = new UnsafeAccessorMemberMatch.Method(Target);
        internal ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver> Registry =>
            Enum.GetValues<UnsafeAccessorMemberKind>().ToImmutableDictionary(kind => kind, _ => (IUnsafeAccessorMemberResolver)this);
        internal IUnsafeAccessorTargetResolver Create(ImmutableDictionary<UnsafeAccessorMemberKind, IUnsafeAccessorMemberResolver>? registry = null) =>
            UnsafeAccessorTargetResolverFactory.Compose(this, this, registry ?? Registry, this, this, this, this);
        internal MethodInstanceModel Accessor(UnsafeAccessorMemberKind kind = UnsafeAccessorMemberKind.Method)
        {
            var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), OwnerDefinition.Key, "Access", true,
                new(Signature.ReturnType, Signature.ParameterTypes), 0)
            { UnsafeAccessor = new((int)kind, null, false, false) };
            return new(definition, Owner, [], definition.Signature);
        }
        public MethodSignature<CliTypeIdentity> Read(MethodDefinitionModel method) => Signature;
        public CliTypeIdentity Read(FieldDefinitionModel field) => throw new NotSupportedException();
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) { ResolvedOwner = identity; return OwnerDefinition; }
        public UnsafeAccessorMemberMatch Resolve(UnsafeAccessorMemberRequest request) { Requests.Add(request); return Match; }
        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            ExceptionNames.Add(fullName);
            var owner = new EntityKey(Assembly, 0x02000010 + ExceptionNames.Count);
            var key = new EntityKey(Assembly, 0x06000010 + ExceptionNames.Count);
            var messageAndCode = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.I4);
            var comException = fullName == "System.Runtime.InteropServices.COMException";
            _exceptionConstructors.Add(key, new(key, owner, ".ctor", false,
                comException ? messageAndCode : MethodSignatureModel.Create(CliValueKind.Void), 1));
            var candidates = ImmutableArray.CreateBuilder<EntityKey>();
            candidates.Add(key);
            if (IncludeExceptionDecoys)
            {
                foreach (var (name, isStatic, signature) in new[]
                {
                    ("Other", false, MethodSignatureModel.Create(CliValueKind.Void)),
                    (".ctor", true, MethodSignatureModel.Create(CliValueKind.Void)),
                    (".ctor", false, MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4)),
                    (".ctor", false, comException
                        ? MethodSignatureModel.Create(CliValueKind.Void)
                        : MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.ManagedReference)),
                })
                {
                    var candidate = new EntityKey(Assembly, key.MetadataToken + candidates.Count);
                    _exceptionConstructors.Add(candidate, new(candidate, owner, name, isStatic, signature, 1));
                    candidates.Add(candidate);
                }
            }
            var split = fullName.LastIndexOf('.');
            return new(owner, fullName[..split], fullName[(split + 1)..], false, [], candidates.ToImmutable());
        }
        public MethodDefinitionModel GetMethod(EntityKey key) => _exceptionConstructors[key];
        public UnsafeAccessorNamedType Resolve(string typeName, UnsafeAccessorTypeNameScope scope)
        {
            TypeNameRequests.Add((typeName, scope.Assembly));
            TypeNameScopes.Add(scope);
            if (NamedResults.TryGetValue(typeName, out var result)) return result;
            return NamedTypes.GetValueOrDefault(typeName) is { } definition
                ? new(CliTypeIdentity.FromDefinition(definition))
                : UnsafeAccessorNamedType.Fails(UnsafeAccessorFailure.TypeLoad);
        }
        public CliTypeIdentity Resolve(CliTypeIdentity type) => throw new NotSupportedException();
        public MethodSignatureModel Resolve(MethodSignatureModel signature) => throw new NotSupportedException();
        public CliTypeIdentity Resolve(CliTypeIdentity type, CliGenericContext genericContext)
        {
            StackResolutions++;
            return type.Substitute(genericContext.TypeArguments, genericContext.MethodArguments);
        }
        public MethodSignatureModel Resolve(MethodSignatureModel signature, CliGenericContext genericContext)
        {
            StackResolutions++;
            return signature.Substitute(genericContext.TypeArguments, genericContext.MethodArguments);
        }
    }
}
