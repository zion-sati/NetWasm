// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ListedTypeRuleTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public sealed class Plain;
        public sealed class Started { public static int Value; static Started() => Value = 1; }
        public struct Pair { public int First; }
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
        UnitQueryKind.ManagedCallSite, UnitQueryKind.ByRefEffects, UnitQueryKind.RootMap, UnitQueryKind.EnumMetadata, UnitQueryKind.StaticInitializerGuard,
        UnitQueryKind.ExceptionMetadata, UnitQueryKind.StackTraceDirectMethodId, UnitQueryKind.StackTraceConstructedMethodId,
        UnitQueryKind.StackTraceLocationSymbols, UnitQueryKind.FunctionAddress, UnitQueryKind.AllocatingMethod, UnitQueryKind.AllocatingConstructedMethod,
        UnitQueryKind.HostCallback, UnitQueryKind.JavaScriptAsyncBinding, UnitQueryKind.MemberExecution, UnitQueryKind.NativeImport, UnitQueryKind.NativeCallback,
        UnitQueryKind.StructEquality, UnitQueryKind.StructHashCode,
    ];

    // These list what an edit adds no more of without a whole compile: enums, instantiations, delegates and what has a finalizer. A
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
        (UnitQueryKind.MetadataTypeDescriptors, new StaticConstructorRule()), (UnitQueryKind.UninitializedObjectTypes, new UninitializedObjectRule()),
        (UnitQueryKind.StructMarshalling, new StructMarshallingRule()),
    ];

    public void Dispose() => _program.Dispose();

    // What an added type changes in each kind of answer the program's functions were compiled from. A new kind belongs in one of the lists.
    [Fact]
    public void EveryKindOfAnswerIsDecided()
    {
        Assert.Equal(Enum.GetValues<UnitQueryKind>(), [.. OfOneThing.Concat(OfOtherTypes).Concat(OfTheStart).Concat(Lists.Select(static list => list.Kind)).Order()]);
        Assert.Equal([UnitTypeCaseReason.UninitializedObjects, UnitTypeCaseReason.StaticConstructors, UnitTypeCaseReason.StructMarshalling],
            Lists.Select(static list => list.Rule.Reason).Order());
    }

    [Fact]
    public void EachListTakesItsKindOfType()
    {
        Assert.Equal((UnitTypeCaseReason.UninitializedObjects, "Laid Plain Started"), Listed(new UninitializedObjectRule()));
        Assert.Equal((UnitTypeCaseReason.StaticConstructors, "Shared Started"), Listed(new StaticConstructorRule()));
        Assert.Equal((UnitTypeCaseReason.StructMarshalling, "Laid"), Listed(new StructMarshallingRule()));
    }

    // One more type in the marshalling's lists needs a description that the program does not have.
    [Fact]
    public void OnlyTheMarshallingCannotBeWrittenAgain()
    {
        Assert.Null(((IListedTypeRule)new UninitializedObjectRule()).Obstacle);
        Assert.Null(((IListedTypeRule)new StaticConstructorRule()).Obstacle);
        Assert.Equal("the marshalling of structs lists those it can marshal", new StructMarshallingRule().Obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("type", () => new UninitializedObjectRule().Lists(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("type", () => new StaticConstructorRule().Lists(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => new StaticConstructorRule().Lists(_program.Metadata.Types.First(), null!));
        Assert.Throws<ArgumentNullException>("type", () => new StructMarshallingRule().Lists(null!, _program.Services));
    }

    private (UnitTypeCaseReason Reason, string Names) Listed(IListedTypeRule rule) => (rule.Reason, string.Join(' ', _program.Metadata.Types
        .Where(type => type.Key.Assembly.Name == "App" && type.Name != "<Module>" && rule.Lists(type, _program.Services)).Select(static type => type.Name).Order(StringComparer.Ordinal)));
}
