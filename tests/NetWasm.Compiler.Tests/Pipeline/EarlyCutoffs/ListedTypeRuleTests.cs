// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ListedTypeRuleTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public sealed class Plain;
        public sealed class Started { public static int Value; static Started() => Value = 1; }
        public struct Pair { public int First; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)] public struct Loose { public int First; }
        public ref struct Passing { public int First; }
        public enum Choice { One }
        public static class Shared { public static int Value; static Shared() => Value = 1; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] public sealed class Laid { public int First; }
        """);

    // An added type is not among what these are asked for, or has an answer of its own.
    private static readonly UnitQueryKind[] OfOneThing =
    [
        UnitQueryKind.ObjectLayout, UnitQueryKind.ObjectLayoutLookup, UnitQueryKind.ObjectLayoutOfDefinition, UnitQueryKind.StringTypeId,
        UnitQueryKind.TypeTypeId, UnitQueryKind.ValueLayout, UnitQueryKind.InstanceField, UnitQueryKind.InstanceFieldOfDefinition,
        UnitQueryKind.StaticField, UnitQueryKind.StaticFieldOfDefinition, UnitQueryKind.StringLayout, UnitQueryKind.StringLiterals,
        UnitQueryKind.TypeObjectAddress,
        UnitQueryKind.MethodDescriptorAddress, UnitQueryKind.FieldDescriptorAddress, UnitQueryKind.MemberDescriptorOffsets, UnitQueryKind.ExceptionObject,
        UnitQueryKind.ManagedCallSite, UnitQueryKind.ByRefEffects, UnitQueryKind.RootMap, UnitQueryKind.StaticInitializerGuard,
        UnitQueryKind.ExceptionMetadata, UnitQueryKind.StackTraceDirectMethodId, UnitQueryKind.StackTraceConstructedMethodId,
        UnitQueryKind.StackTraceLocationSymbols, UnitQueryKind.FunctionAddress, UnitQueryKind.AllocatingMethod, UnitQueryKind.AllocatingConstructedMethod,
        UnitQueryKind.HostCallback, UnitQueryKind.JavaScriptAsyncBinding, UnitQueryKind.MemberExecution, UnitQueryKind.NativeImport, UnitQueryKind.NativeCallback,
        UnitQueryKind.StructEquality, UnitQueryKind.StructHashCode,
    ];

    // These list what an edit adds no more of without a whole compile: instantiations, delegates and what has a finalizer. A
    // type test asks the runtime. The code that calls a virtual method is held with the declaration, and only RunClassConstructor
    // asks for every value type.
    private static readonly UnitQueryKind[] OfOtherTypes =
    [
        UnitQueryKind.TypeDescriptors, UnitQueryKind.ConstructedTypeDescriptors, UnitQueryKind.ValueTypeDescriptors, UnitQueryKind.DispatchCallSite,
        UnitQueryKind.TypeTestSite, UnitQueryKind.TypeTestRuns, UnitQueryKind.CallableMethods, UnitQueryKind.Finalizable, UnitQueryKind.DelegateTypes,
        UnitQueryKind.ObjectArrayDelegateAdapter,
    ];

    // The program's start asks for these, and the patch brings it what is new.
    private static readonly UnitQueryKind[] OfTheStart =
    [
        UnitQueryKind.StaticDataEnd, UnitQueryKind.StaticRootTable, UnitQueryKind.DataSegments, UnitQueryKind.TypeTable, UnitQueryKind.TypeObjectCache,
        UnitQueryKind.TargetPlans,
    ];

    // The code that asks for these lists types itself. Each has a rule.
    private static readonly (UnitQueryKind Kind, IListedTypeRule Rule)[] Lists =
    [
        (UnitQueryKind.MetadataTypeDescriptors, new StaticConstructorRule()), (UnitQueryKind.UninitializedObjectTypes, new UninitializedObjectRule(new NullableTypeResolver())),
        (UnitQueryKind.StructMarshalling, new StructMarshallingRule()), (UnitQueryKind.EnumMetadata, new EnumTypeRule()),
    ];

    // These go through the descriptors or the delegates of the program (OfOtherTypes) for the types of their kind.
    private static readonly IListedTypeRule[] OtherLists =
        [new ValueArrayRule(), new SharedArrayRule(), new NullableTypeRule(new NullableTypeResolver()), new ArrayElementRule(new NullableTypeResolver()), new DelegateTypeRule()];

    public void Dispose() => _program.Dispose();

    // What an added type changes in each kind of answer the program's functions were compiled from. A new kind belongs in one of the lists.
    [Fact]
    public void EveryKindOfAnswerIsDecided()
    {
        Assert.Equal(Enum.GetValues<UnitQueryKind>(), [.. OfOneThing.Concat(OfOtherTypes).Concat(OfTheStart).Concat(Lists.Select(static list => list.Kind)).Order()]);
        // The first three are the calls of virtual methods.
        Assert.Equal(Enum.GetValues<UnitTypeCaseReason>().Skip(3), Lists.Select(static list => list.Rule).Concat(OtherLists).Append(new NamedEnumTextRule()).Append(new EnumTableRule()).Select(static rule => rule.Reason).Order());
    }

    [Fact]
    public void EachListTakesItsKindOfType()
    {
        Assert.Equal((UnitTypeCaseReason.UninitializedObjects, "Choice Laid Loose Pair Plain Started"), Listed(new UninitializedObjectRule(new NullableTypeResolver())));
        Assert.Equal((UnitTypeCaseReason.StaticConstructors, "Shared Started"), Listed(new StaticConstructorRule()));
        Assert.Equal((UnitTypeCaseReason.StructMarshalling, "Choice Laid Loose Pair"), Listed(new StructMarshallingRule()));
        Assert.Equal((UnitTypeCaseReason.EnumTypes, "Choice"), Listed(new EnumTypeRule()));
        // Another enum is none that the code names.
        Assert.Equal((UnitTypeCaseReason.NamedEnumText, ""), Listed(new NamedEnumTextRule()));
        Assert.Equal((UnitTypeCaseReason.EnumTables, ""), Listed(new EnumTableRule()));
        Assert.All(OtherLists, rule => Assert.Equal("", Listed(rule).Names));
    }

    // The object it asks for is one of the value.
    [Fact]
    public void NoUninitializedObjectIsANullable()
    {
        var (app, definition) = (new AssemblyIdentity("App"), new TypeDefinitionModel(new(new("App"), 0x02000009), "", "Changed", true, [], []));
        var pair = CliTypeIdentity.Named(app, "", "Pair", true);
        var rule = new UninitializedObjectRule(new NullableTypeResolver());

        Assert.True(rule.Lists(new(pair, definition), _program.Services));
        Assert.False(rule.Lists(new(CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Nullable`1", true), [pair]), definition), _program.Services));
    }

    public static TheoryData<string, int[]> Kinds() => new()
    {
        { "class", [] },
        { "Pair[]", [(int)UnitTypeCaseReason.ValueArrays] },
        { "Pair[,]", [(int)UnitTypeCaseReason.ValueArrays] },
        { "Pair*[]", [(int)UnitTypeCaseReason.ValueArrays] },
        { "class[]", [(int)UnitTypeCaseReason.SharedArrays] },
        { "class[,]", [(int)UnitTypeCaseReason.SharedArrays] },
        { "Pair?", [(int)UnitTypeCaseReason.NullableTypes, (int)UnitTypeCaseReason.ArrayElements] },
        { "Pair?[]", [(int)UnitTypeCaseReason.ValueArrays] },
        { "Pair*", [(int)UnitTypeCaseReason.ArrayElements] },
        { "delegate*", [(int)UnitTypeCaseReason.ArrayElements] },
        { "delegate", [(int)UnitTypeCaseReason.DelegateTypes] },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TheListsOfArraysNullableTypesAndDelegatesTakeTheirs(string kind, int[] reasons)
    {
        var app = new AssemblyIdentity("App");
        var pair = CliTypeIdentity.Named(app, "", "Pair", true);
        var plain = CliTypeIdentity.Named(app, "", "Plain", false);
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Nullable`1", true), [pair]);
        var definition = new TypeDefinitionModel(new(app, 0x02000009), "", "Changed", false, [], []);
        var type = kind switch
        {
            "class" => new ListedType(plain, definition),
            "Pair[]" => new(CliTypeIdentity.SzArray(pair), null),
            "Pair[,]" => new(CliTypeIdentity.Array(pair, 2), null),
            "Pair*[]" => new(CliTypeIdentity.SzArray(CliTypeIdentity.UnmanagedPointer(pair)), null),
            "class[]" => new(CliTypeIdentity.SzArray(plain), null),
            "class[,]" => new(CliTypeIdentity.Array(plain, 2), null),
            "Pair?" => new(nullable, definition),
            "Pair?[]" => new(CliTypeIdentity.SzArray(nullable), null),
            "Pair*" => new(CliTypeIdentity.UnmanagedPointer(pair), null),
            "delegate*" => new(CliTypeIdentity.FunctionPointer(new(0, 0, 0, MethodSignatureModel.Create(CliValueKind.I4))), null),
            _ => new ListedType(plain, definition with { IsDelegate = true }),
        };

        Assert.Equal(reasons, OtherLists.Where(rule => rule.Lists(type, _program.Services)).Select(static rule => (int)rule.Reason));
        Assert.All(OtherLists, static rule => Assert.Null(rule.Obstacle));
    }

    // An array or a pointer has no definition of its own for these to look at.
    [Fact]
    public void TheListsOfClassesTakeNoArray() =>
        Assert.All(Lists, list => Assert.False(list.Rule.Lists(new(CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)), null), _program.Services)));

    // One more type in the marshalling's lists needs a description that the program does not have.
    [Fact]
    public void OnlyTheMarshallingCannotBeWrittenAgain()
    {
        Assert.Null(((IListedTypeRule)new UninitializedObjectRule(new NullableTypeResolver())).Obstacle);
        Assert.Null(((IListedTypeRule)new StaticConstructorRule()).Obstacle);
        Assert.Equal("the marshalling of structs lists those it can marshal", new StructMarshallingRule().Obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new UninitializedObjectRule(null!));
        Assert.Throws<ArgumentNullException>("type", () => new UninitializedObjectRule(new NullableTypeResolver()).Lists(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("type", () => new StaticConstructorRule().Lists(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => new StaticConstructorRule().Lists(new(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference), _program.Metadata.Types.First()), null!));
        Assert.Throws<ArgumentNullException>("type", () => new StructMarshallingRule().Lists(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("type", () => new EnumTypeRule().Lists(null!, _program.Services));
        Assert.Null(((IListedTypeRule)new EnumTypeRule()).Obstacle);
        // Another enum is none that the code names.
        Assert.Equal((UnitTypeCaseReason.NamedEnumText, ""), Listed(new NamedEnumTextRule()));
        Assert.All(OtherLists, rule => Assert.Throws<ArgumentNullException>("type", () => rule.Lists(null!, _program.Services)));
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new NullableTypeRule(null!));
        Assert.Throws<ArgumentNullException>("nullableTypes", () => new ArrayElementRule(null!));
    }

    private (UnitTypeCaseReason Reason, string Names) Listed(IListedTypeRule rule) => (rule.Reason, string.Join(' ', _program.Metadata.Types
        .Where(type => type.Key.Assembly.Name == "App" && type.Name != "<Module>" && rule.Lists(new(CliTypeIdentity.FromDefinition(type), type), _program.Services)).Select(static type => type.Name).Order(StringComparer.Ordinal)));
}
