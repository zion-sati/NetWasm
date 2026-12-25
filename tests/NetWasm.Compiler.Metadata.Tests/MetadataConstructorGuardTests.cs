// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

// Every collaborator a metadata actor takes is required: its constructor rejects each missing one by name.
public sealed class MetadataConstructorGuardTests
{
    private static readonly string[] Actors =
    [
        "NetWasm.Compiler.Metadata.CilTryReentryLowerer",
        "NetWasm.Compiler.Metadata.Assemblies.AssemblyDefinitionReader",
        "NetWasm.Compiler.Metadata.Assemblies.AssemblyDefinitionTableReader",
        "NetWasm.Compiler.Metadata.Assemblies.Attributes.AttributeFinder",
        "NetWasm.Compiler.Metadata.Assemblies.Attributes.AttributeTypeNameReader",
        "NetWasm.Compiler.Metadata.Assemblies.Attributes.FeatureSwitchNameReader",
        "NetWasm.Compiler.Metadata.Assemblies.Attributes.InlineArrayLengthReader",
        "NetWasm.Compiler.Metadata.Assemblies.Fields.FieldDefinitionReader",
        "NetWasm.Compiler.Metadata.Assemblies.Interop.GeneratedExportDecliner",
        "NetWasm.Compiler.Metadata.Assemblies.Interop.GeneratedExportWrapperFinder",
        "NetWasm.Compiler.Metadata.Assemblies.Interop.InteropAttributeReader",
        "NetWasm.Compiler.Metadata.Assemblies.Interop.InteropDeclarationReader",
        "NetWasm.Compiler.Metadata.Assemblies.Interop.JavaScriptImportBinder",
        "NetWasm.Compiler.Metadata.Assemblies.Interop.NonNullableReader",
        "NetWasm.Compiler.Metadata.Assemblies.ManagedAssemblyParser",
        "NetWasm.Compiler.Metadata.Assemblies.Methods.MethodDefinitionReader",
        "NetWasm.Compiler.Metadata.Assemblies.Methods.NativeImportMethodBuilder",
        "NetWasm.Compiler.Metadata.Assemblies.Methods.RuntimeAsyncDeclarationReader",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.AssemblyStructSource",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.AssemblyStructStubLayer",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.CrossAssemblyStructStubLayer",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.DelegateStubLayer",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.FunctionPointerStubLayer",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.NativeDelegateDeclarationReader",
        "NetWasm.Compiler.Metadata.Assemblies.StructStubs.NativeStructStubLayer",
        "NetWasm.Compiler.Metadata.Assemblies.Types.EnumDefinitionValidator",
        "NetWasm.Compiler.Metadata.Assemblies.Types.TypeDefinitionReader",
        "NetWasm.Compiler.Metadata.Inputs.AssemblyEntityFingerprinterFactory",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.BesideObjectFieldClassifier",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.DefinitionIdentityReader",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.DefinitionRenamer",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.GeneratedNameChooser",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.IdentityDefinitionNamer",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.IdentityDefinitionNamerFactory",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.ImageDefinitionReader",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.KeptDefinitionReader",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.MethodOrdinalReader",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.OrdinalOwnerFinder",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.OrdinalOwnerFinderFactory",
        "NetWasm.Compiler.Metadata.Inputs.Definitions.TokenDefinitionNamer",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeArrayFieldPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeBaseLayoutPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeClassFieldPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeFieldPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeReferenceFieldPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeStructFieldsPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeStructLayoutPlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeStructTypePlanner",
        "NetWasm.Compiler.Metadata.NativeStructs.NativeStructurePlanner",
        "NetWasm.Compiler.Metadata.NativeStubs.NativeVariadicDeclarationReader",
        "NetWasm.Compiler.Metadata.NativeStubs.NativeVariadicSignatureLowerer",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeDelegateFieldFinder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeDelegateUseFinder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits.RuntimeAsyncAwaitClassifier",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks.CilStackTypeResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks.PushedTypeReader",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs.AsyncIteratorMemberFinder",
        "NetWasm.Compiler.Metadata.Inputs.CompilationInputReader",
        "NetWasm.Compiler.Metadata.Inputs.EntityFingerprinterFactory",
        "NetWasm.Compiler.Metadata.Inputs.EntityFingerprinter",
        "NetWasm.Compiler.Metadata.Inputs.AssemblyShapeFingerprinter",
        "NetWasm.Compiler.Metadata.Inputs.MethodBodyContentWriter",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.AsyncIteratorRewriter",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances.RuntimeAsyncBodyResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances.RuntimeAsyncOwnerResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances.RuntimeAsyncResumerResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness.CilLivenessAnalyzer",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness.FlowPredecessorFinder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering.RuntimeAsyncSavedValueFinder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachineRewriter",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.KickoffAwaitBuilder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.NopFreeBodyBuilder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.StateComparisonDecider",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.StateMachineAwaitRewriter",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.StateReadFolder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.StateSwitchChainFolder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines.StateTestReader",
        "NetWasm.Compiler.Metadata.TryReentries.CopiedInstructionRetargeter",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.BlittableArrayArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.ByReferenceDelegateArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.ByReferenceHandleArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.ByReferenceScalarArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.ByReferenceStringArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.ConvertedArrayArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.DelegateArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.HandleArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.HandleRefArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.ScalarArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.StringArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.StringBuilderArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.StructArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.StructArrayArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments.Utf16ArrayArgumentPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.NativeCallbackValidator",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.NativeHandleConstructorResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.NativeHandleKindFinder",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.NativeStructCopierResolver",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results.DelegateResultPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results.HandleResultPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results.ScalarResultPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results.StringResultPlanner",
        "NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results.StructResultPlanner",
        "NetWasm.Compiler.Metadata.TryReentries.ReenteredInstructionWriter",
        "NetWasm.Compiler.Metadata.TryReentries.TryEntryPointBuilder",
        "NetWasm.Compiler.Metadata.TryReentries.TryReentryFinder",
        "NetWasm.Compiler.Metadata.FrameworkFieldContractValidator",
        "NetWasm.Compiler.Metadata.FrameworkMethodContractValidator",
        "NetWasm.Compiler.Metadata.RequiredTypeDependencyValidator",
    ];

    public static TheoryData<string, int> MissingDependencies()
    {
        var data = new TheoryData<string, int>();
        foreach (var name in Actors)
        {
            for (var index = 0; index < Constructor(name).GetParameters().Length; index++)
            {
                data.Add(name, index);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(MissingDependencies))]
    public void ConstructorsRejectEveryMissingDependency(string actor, int missing)
    {
        var constructor = Constructor(actor);
        var parameters = constructor.GetParameters();
        var arguments = parameters.Select(static parameter => Placeholder(parameter.ParameterType)).ToArray();
        arguments[missing] = null;

        var exception = Assert.Throws<TargetInvocationException>(() => constructor.Invoke(arguments));

        Assert.Equal(parameters[missing].Name, Assert.IsType<ArgumentNullException>(exception.InnerException).ParamName);
    }

    // The public constructor reads the snapshot's assemblies; the internal one takes them read.
    [Fact]
    public void ConstraintReadersRequireTheirMetadataAndDefinitions()
    {
        var definitions = (ITypeDefinitionResolver)Placeholder(typeof(ITypeDefinitionResolver))!;
        Assert.Throws<ArgumentNullException>("metadata", () => new MetadataGenericParameterConstraintReader(
            (MetadataCompilationSnapshot)null!, definitions));
        Assert.Throws<ArgumentNullException>("assemblies", () => new MetadataGenericParameterConstraintReader(
            (ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot>)null!, definitions));
        Assert.Throws<ArgumentNullException>("definitions", () => new MetadataGenericParameterConstraintReader(
            ImmutableDictionary<AssemblyIdentity, MetadataAssemblySnapshot>.Empty, null!));
    }

    private static ConstructorInfo Constructor(string name) => Assert.Single(
        typeof(ManagedAssembly).Assembly.GetType(name, throwOnError: true)!
            .GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));

    private static object? Placeholder(Type type) =>
        type.IsValueType ? Activator.CreateInstance(type)
        // A delegate is one that returns its result type's default.
        : typeof(Delegate).IsAssignableFrom(type) ? Expression.Lambda(type, Expression.Default(type.GetMethod("Invoke")!.ReturnType),
            type.GetMethod("Invoke")!.GetParameters().Select(parameter => Expression.Parameter(parameter.ParameterType))).Compile()
        : type.IsInterface ? DispatchProxy.Create(type, typeof(UnusedDependencyProxy))
        : RuntimeHelpers.GetUninitializedObject(type);

#pragma warning disable CA1852 // DispatchProxy requires an inheritable proxy base type.
    private class UnusedDependencyProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException();
    }
#pragma warning restore CA1852
}
