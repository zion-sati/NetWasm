// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DynamicCasts;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Makes the reductions a full compile and an edited method share, over the parts either analyzes methods with.</summary>
internal static class BodyReductionsFactory
{
    internal static BodyReductions Create(
        MethodAnalysisParts parts,
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IControlFlowGraphBuilderFactory graphBuilders,
        WasmOptimizationSettings settings,
        IRuntimeIntrinsicRegistry intrinsics)
    {
        MethodSpecializer Branches() => new([ConstantBranchFoldingFactory.Create(graphBuilders.Create())]);
        var foldsWholeProgram = settings.UnwrittenStaticFieldFolding == UnwrittenStaticFieldFoldingPolicy.WholeProgram;
        return new(parts.RuntimeTypeAttributeQueries, Lookups(),
            VirtualDirectCallProgramReducerFactory.Create(typeFinder, methodRepository, parts.DelegateTypeRecognizer, intrinsics))
        {
            DynamicCasts = Casts(),
            // An isinst no allocated type passes reads null, as its emitted test does.
            UnmatchedTypeTests = foldsWholeProgram ? new UnmatchedTypeTestProgramReducer(Branches()) : null,
            // GetType() of a value the program allocates one type for names that type, unless a patch may add another.
            SoleAllocatedTypes = foldsWholeProgram && settings.ProgramTypes == ProgramTypesPolicy.Closed
                ? new SoleAllocatedTypeProgramReducer(
                    new GetTypeSiteFinder(new ReceiverStaticTypeReader(new ArgumentTypeReader()), new BranchTargetFinder()),
                    new RetypedSoleAllocatedTypeResolver(new SoleAllocatedTypeResolver(parts.Relationships, parts.RelationshipKeys), parts.RetypedReferences),
                    new TypeComparisonFolder(),
                    Branches())
                : null,
        };

        IReachableProgramReducer Lookups()
        {
            if (!new MethodDeclarationDetector(methodRepository).Detect(metadata.Types, MethodLookupApis.OwnerTypes, MethodLookupApis.Operations))
                return EmptyProgramReducer.Instance;
            var associatedProperty = typeFinder.FindType("System.Reflection.MethodInfo", "Type.GetMethod, GetProperty or GetField").Methods
                .Select(methodRepository.GetMethod)
                .Single(method => method.Name == "get_AssociatedProperty" && !method.IsStatic);
            return RuntimeTypeMethodLookupReducerFactory.Create(parts.Calls, new ControlFlowGraphBuilderFactory().Create(),
                new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
                    .Create(typeRepository, fieldRepository, methodRepository),
                parts.BaseTypes, typeDefinitions, methodRepository, methodInstances, symbols,
                fieldRepository,
                new MetadataPropertyAccessorResolver(
                    [.. metadata.Assemblies.SelectMany(assembly => assembly.Properties.Values)], methodInstances),
                methodInstances.ResolveMethodInstance(associatedProperty.Key.Assembly,
                    associatedProperty.Key.MetadataToken, associatedProperty.Name, 0));
        }

        // A program that allocates a class implementing IDynamicInterfaceCastable has its interface casts, array stores and
        // calls ask such an object, as .NET's runtime does.
        DynamicInterfaceCastableProgramReducer? Casts()
        {
            if (metadata.Types.FirstOrDefault(type => type.FullName == "System.Runtime.InteropServices.IDynamicInterfaceCastable" &&
                    type.Key.Assembly == typeFinder.FindType("System.Object", "the root of every type").Key.Assembly) is not { } castableType)
            {
                return null;
            }
            var castable = typeIdentities.GetTypeIdentity(castableType.Key);
            var helpers = new DynamicCastHelperResolver(typeFinder, methodRepository, methodInstances, symbols);
            return new DynamicInterfaceCastableProgramReducer(parts.Relationships, symbols,
                new DynamicCastUseDetector(parts.Calls, typeDefinitions),
                new DynamicCastBodyRewriter(parts.Types, parts.Calls, typeDefinitions,
                    new DynamicImplementationInterfaceFinder(metadata, typeIdentities, implementedInterfaces,
                        new CustomAttributeDescriptorReaderFactory().Create(metadata, typeDefinitions, typeIdentities),
                        parts.Relationships),
                    parts.DispatchTargets,
                    helpers,
                    new AskedInstructionClassifier(helpers),
                    castable),
                castable);
        }
    }
}
