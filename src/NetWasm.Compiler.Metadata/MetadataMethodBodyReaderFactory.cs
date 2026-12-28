// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Instances;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata;

public sealed class MetadataMethodBodyReaderFactory(
    IMetadataCompilationMaterializationFactory materializations,
    ITypeDefinitionResolverFactory definitions,
    ITypeRepositoryFactory types,
    IFieldRepositoryFactory fields,
    IMethodRepositoryFactory methods,
    ISymbolFormatterFactory symbols) : IMethodBodyReaderFactory
{
    private readonly IMetadataCompilationMaterializationFactory _materializations =
        materializations ?? throw new ArgumentNullException(nameof(materializations));
    private readonly ITypeDefinitionResolverFactory _definitions =
        definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ITypeRepositoryFactory _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepositoryFactory _fields =
        fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IMethodRepositoryFactory _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ISymbolFormatterFactory _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));

    public IMethodBodyReader Create(MetadataCompilationSnapshot snapshot, RuntimeAsyncLowering? lowering = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lowering ??= new RuntimeAsyncLowering();
        var materialized = _materializations.Create(snapshot);
        var availability = new MetadataAvailabilityValidator(new MetadataLifetime());
        var typeDefinitions = _definitions.Create(snapshot);
        var types = _types.Create(snapshot);
        var methods = _methods.Create(snapshot);
        var fields = _fields.Create(snapshot);
        var signatureTypes = new MetadataSignatureTypeResolver(
            new MetadataTypeResolver(typeDefinitions),
            new MetadataTypeIdentityResolver(types));
        var signatureComparer = new SignatureTypeComparer();
        var stackTypes = new MetadataStackTypeResolver(typeDefinitions);
        var methodReferences = new MetadataMethodReferenceResolver(
            new MetadataEntityHandleReader(),
            signatureTypes,
            signatureComparer,
            types,
            typeDefinitions,
            methods,
            new ArrayMethodResolver(signatureComparer, stackTypes),
            stackTypes,
            new FrameworkMethodContractValidator(new MetadataAssemblyResolver(
                materialized.MetadataAssemblies, ImmutableDictionary<string, string>.Empty, availability)),
            new RuntimeTypeDefinitions(materialized.MetadataAssemblies),
            materialized.OriginalContractTypes,
            new MetadataCrossAssemblyPrivateAccessValidator(new MetadataAssemblyResolver(
                materialized.MetadataAssemblies, ImmutableDictionary<string, string>.Empty, availability)),
            new MetadataBaseTypeIdentityResolver(typeDefinitions,
                new MetadataAssemblyResolver(materialized.MetadataAssemblies,
                    materialized.ReferenceAssemblyAliases, availability), signatureTypes));
        var symbols = _symbols.Create(snapshot);
        var methodBodies = new MetadataMethodBodyBlockReader(symbols, snapshot.ReadMethods);
        var fieldReferences = new MetadataFieldReferenceResolver(
            new MetadataEntityHandleReader(),
            signatureTypes,
            new FieldSignatureContextResolver(),
            types,
            typeDefinitions,
            fields,
            stackTypes,
            new FrameworkFieldContractValidator(new MetadataAssemblyResolver(
                materialized.MetadataAssemblies, ImmutableDictionary<string, string>.Empty, availability)),
            new RuntimeTypeDefinitions(materialized.MetadataAssemblies),
            materialized.OriginalContractTypes,
            new MetadataCrossAssemblyPrivateAccessValidator(new MetadataAssemblyResolver(
                materialized.MetadataAssemblies, ImmutableDictionary<string, string>.Empty, availability)));
        ICilDecoderFactory decoders = new CilDecoderFactory(
            methodBodies,
            symbols,
            methodReferences,
            new MetadataTypeEntityResolver(signatureTypes, typeDefinitions),
            fieldReferences,
            new MetadataTypeSignatureResolver(
                signatureTypes,
                stackTypes),
            new MetadataCallSiteSignatureResolver(stackTypes),
            stackTypes,
            new TypedReferenceCallResolver(new MetadataTypeFinderFactory(_materializations), snapshot, methods, stackTypes));
        var assemblies = new ManagedAssemblyResolver(
            materialized.Assemblies.ToImmutableDictionary(
                assembly => assembly.Identity.Name,
                StringComparer.Ordinal),
            materialized.ReferenceAssemblyAliases,
            availability);
        if (!snapshot.CallReplacements.IsEmpty)
            decoders = new CallReplacingCilDecoderFactory(decoders, snapshot.CallReplacements, assemblies, methodReferences);
        var comparisons = new IntegerComparisonOperationDecider();
        // Each actor that needs the runtime async members makes its resolver from this, when it first needs one.
        Func<IRuntimeAsyncMemberResolver> runtimeAsyncMembers = () => new RuntimeAsyncMemberResolver(
            new MetadataTypeFinderFactory(_materializations), snapshot, methods, fields, typeDefinitions, stackTypes);
        var iteratorMembers = new Lazy<IRuntimeAsyncMemberResolver>(runtimeAsyncMembers);
        var runtimeAsyncSources = new RuntimeAsyncSourceReader(decoders, assemblies,
            new CachedStateMachineBodyBuilder(new StateMachineBodyBuilder(decoders, assemblies, methods,
                StateMachineRewriterFactory.Create(runtimeAsyncMembers, fields, new CilBodyLayout(), stackTypes, comparisons))),
            new CachedStateMachineBodyBuilder(new AsyncIteratorBodyBuilder(decoders, assemblies, methods,
                AsyncIteratorRewriterFactory.Create(() => iteratorMembers.Value, fields, new CilBodyLayout(), comparisons),
                new KickoffAwaitBuilder(() => iteratorMembers.Value, new CilBodyLayout()))));
        // A compile whose analysis stays within each method (the early cutoff's) lowers every await as one that may
        // suspend; any other knows which lowered methods cannot (RuntimeAsyncSuspensionFacts).
        IRuntimeAsyncSuspensionFacts suspensions = lowering.WholeProgramSuspension
            ? new RuntimeAsyncSuspensionFacts(runtimeAsyncSources, runtimeAsyncMembers, RuntimeAsyncAwaitClassifierFactory.Create())
            : new AnyRuntimeAsyncMethodMaySuspend();
        var catches = new RuntimeAsyncCatchEmitter(runtimeAsyncMembers);
        // Bodies are separated where the whole-program facts fold the context question, as the suspension facts are, and
        // only in a program that refers to no API changing an ambient context, where the question folds to false.
        IRuntimeAsyncBodyPlacement bodyPlacement = lowering.WholeProgramSuspension &&
            !AmbientContextWriterFinderFactory.Create().Finds(snapshot)
                ? new SeparateRuntimeAsyncBodies()
                : new NoSeparateRuntimeAsyncBodies();
        var marshallingMethods =
            new NativeMarshallingMethodFinder(new MetadataTypeFinderFactory(_materializations), snapshot, methods);
        var delegatePointers = new NativeDelegatePointerMemberFinder(new MetadataTypeFinderFactory(_materializations), snapshot, methods);
        var delegateTypes = new NativeDelegateTypeFinder(typeDefinitions, methods);
        var nativeCallbacks = new NativeCallbackFinder(delegateTypes, methods);
        var blittable = new NativeBlittableTypeClassifier(typeDefinitions, fields);
        var structLayouts = new NativeStructLayoutPlannerFactory().Create(new CompilationNativeStructSource(typeDefinitions, fields));
        return new RememberingMethodBodyReader(new MetadataMethodBodyReader(
            decoders,
            assemblies,
            methodReferences,
            symbols,
            new UnsafeAccessorTargetResolverFactory(materialized, typeDefinitions, types, methods, fields, stackTypes),
            new UnsafeAccessorBodyBuilder(),
            new AccessorTypeNameReader(),
            new DelegateAsynchronousCallBodyBuilder(new MetadataTypeFinderFactory(_materializations), snapshot, methods),
            new UnsafeIntrinsicBodyBuilder(),
            new NativeDelegateBodyBuilder(delegateTypes, typeDefinitions, methods,
                new NativeDelegateUseFinder(new NativeDelegateHolderFinder(delegateTypes, structLayouts),
                    new NativeDelegateFieldFinder(delegateTypes, fields)), snapshot,
                new NativeDelegatePointerBodyBuilder(nativeCallbacks, delegatePointers)),
            new UnboundNativeImportBodyBuilder(new MetadataTypeFinderFactory(_materializations), snapshot, methods),
            new HostlessJavaScriptImportBodyBuilder(new MetadataTypeFinderFactory(_materializations), snapshot, methods),
            new NativeMarshallingStubBodyBuilder(methods, () => NativeMarshallingClassifierFactory.Create(
                typeDefinitions,
                new MetadataBaseTypeIdentityResolver(typeDefinitions,
                    new MetadataAssemblyResolver(materialized.MetadataAssemblies,
                        materialized.ReferenceAssemblyAliases, availability), signatureTypes),
                methods,
                blittable,
                new NativeMarshallingMembers(new MetadataTypeFinderFactory(_materializations), snapshot, marshallingMethods, fields),
                new NativeArrayMethodResolver(marshallingMethods, new MetadataTypeFinderFactory(_materializations), snapshot),
                new NativeStringBuilderMethodResolver(marshallingMethods),
                new NativeStructCopierFactory(structLayouts), delegateTypes, nativeCallbacks),
                new CilBodyLayout(),
                new NativeMarshallingStubPlanner(),
                new NativeLastErrorPlanner(
                    new NativeLastErrorMemberFinder(new MetadataTypeFinderFactory(_materializations), snapshot, methods)),
                new NativeDelegatePointerFinder(new MetadataTypeFinderFactory(_materializations), snapshot, fields)),
            new NativeDelegateCallbackBodyBuilder(methods, delegatePointers, new NativeCallbackClassifier(
                new NativeMarshallingMembers(new MetadataTypeFinderFactory(_materializations), snapshot, marshallingMethods, fields),
                new NativeStructCopierFactory(structLayouts), delegateTypes, new NativeCallbackArrayClassifier(
                    new NativeMarshallingMembers(new MetadataTypeFinderFactory(_materializations), snapshot, marshallingMethods, fields),
                    blittable,
                    new NativeArrayMethodResolver(marshallingMethods, new MetadataTypeFinderFactory(_materializations), snapshot),
                    new NativeStructCopierFactory(structLayouts))),
                new CilBodyLayout()),
            new MissingMemberBodyBuilder(new MetadataTypeFinderFactory(_materializations), snapshot, methods),
            new MissingTypeFinder(typeDefinitions),
            RuntimeAsyncBodyBuilderFactory.Create(
                runtimeAsyncMembers,
                () => new RuntimeAsyncFrameLayoutResolver(new MetadataTypeFinderFactory(_materializations), snapshot, fields,
                    typeDefinitions),
                typeDefinitions,
                new CilBodyLayout(),
                symbols,
                methods,
                fields,
                stackTypes,
                suspensions,
                new RuntimeAsyncActivationGuardSelector(new SelfGuardedActivation(runtimeAsyncMembers, catches),
                    new EntryGuardedBody()),
                new RuntimeAsyncDirectSiteEmitter(runtimeAsyncMembers, new RuntimeAsyncBodyResolver(methods), bodyPlacement),
                lowering.MarksSuspendPaths),
            new RuntimeAsyncResumerBodyBuilder(methods),
            new RuntimeAsyncEntryBuilder(runtimeAsyncMembers, new RuntimeAsyncBodyResolver(methods), new CilBodyLayout(), catches, symbols),
            runtimeAsyncSources,
            methods,
            bodyPlacement,
            new RuntimeAsyncOwnerResolver(methods),
            new NativeImportForwarderBodyBuilder(methods),
            new NativeImportAddressRedirector(methods),
            new MetadataUpdateNotificationBodyBuilder(new MetadataUpdateHandlerFinder(new AttributeTypeNameReader(new TypeDefinitionNameReader())), snapshot, typeDefinitions, methods)));
    }
}
