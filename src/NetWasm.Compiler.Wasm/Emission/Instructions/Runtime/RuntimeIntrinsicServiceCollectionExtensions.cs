// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal static class RuntimeIntrinsicServiceCollectionExtensions
{
    public static IServiceCollection AddWasmRuntimeIntrinsicEmission(
        this IServiceCollection services)
    {
        services.AddSingleton<StringLengthIntrinsicEmitter>();
        services.AddSingleton<IArrayReceiverValidator, ArrayReceiverValidator>();
        services.AddSingleton<IArrayLengthEmitter, ArrayLengthEmitter>();
        services.AddSingleton<ArrayLengthIntrinsicEmitter>();
        services.AddSingleton<ArrayRankIntrinsicEmitter>();
        services.AddSingleton<ArrayGetLengthIntrinsicEmitter>();
        services.AddSingleton<ArrayGetLowerBoundIntrinsicEmitter>();
        services.AddSingleton<ArrayGetValueIntrinsicEmitter>();
        services.AddSingleton<ObjectCloneIntrinsicEmitter>();
        services.AddSingleton<ArrayElementTypeIntrinsicEmitter>();
        services.AddSingleton<ArrayPrimitiveElementTypeIntrinsicEmitter>();
        services.AddSingleton<AllocateUninitializedArrayIntrinsicEmitter>();
        services.AddSingleton<ArraySetValueIntrinsicEmitter>();
        services.AddSingleton<ArrayCreateInstanceIntrinsicEmitter>();
        services.AddSingleton<ArrayCreateRectangularInstanceIntrinsicEmitter>();
        services.AddSingleton<ArrayCreateSharedInstanceIntrinsicEmitter>();
        services.AddSingleton<RunClassConstructorIntrinsicEmitter>();
        services.AddSingleton<AllocateUninitializedObjectIntrinsicEmitter>();
        services.AddSingleton<StructMarshallingDataIntrinsicEmitter>();
        services.AddSingleton<StructMarshallingConstructIntrinsicEmitter>();
        services.AddSingleton<StructMarshallingObjectStartIntrinsicEmitter>();
        services.AddSingleton<ArrayCopyIntrinsicEmitter>();
        services.AddSingleton<ArrayClearIntrinsicEmitter>();
        services.AddSingleton<ArrayCloneIntrinsicEmitter>();
        services.AddSingleton<ArrayCloneRangeIntrinsicEmitter>();
        services.AddSingleton<StringCharacterAtIntrinsicEmitter>();
        services.AddSingleton<StringGetRawDataReferenceIntrinsicEmitter>();
        services.AddSingleton<StringLiteralsStartIntrinsicEmitter>();
        services.AddSingleton<StringLiteralsEndIntrinsicEmitter>();
        services.AddSingleton<StringEqualsOrdinalIntrinsicEmitter>();
        services.AddSingleton<StringAllocateIntrinsicEmitter>();
        services.AddSingleton<JSObjectDisposeIntrinsicEmitter>();
        services.AddSingleton<JSSubscriptionDisposeIntrinsicEmitter>();
        services.AddSingleton<GcCollectIntrinsicEmitter>();
        services.AddSingleton<WeakHandleCreateIntrinsicEmitter>();
        services.AddSingleton<WeakHandleGetIntrinsicEmitter>();
        services.AddSingleton<WeakHandleSetIntrinsicEmitter>();
        services.AddSingleton<WeakHandleReleaseIntrinsicEmitter>();
        services.AddSingleton<EphemeronHandleCreateIntrinsicEmitter>();
        services.AddSingleton<EphemeronHandleGetKeyIntrinsicEmitter>();
        services.AddSingleton<EphemeronHandleGetValueIntrinsicEmitter>();
        services.AddSingleton<EphemeronHandleSetTargetToNullIntrinsicEmitter>();
        services.AddSingleton<EphemeronHandleSetValueIntrinsicEmitter>();
        services.AddSingleton<StackTraceRegisterSymbolIntrinsicEmitter>();
        services.AddSingleton<EphemeronHandleReleaseIntrinsicEmitter>();
        services.AddSingleton<GcHandleCreateIntrinsicEmitter>();
        services.AddSingleton<GcHandleGetIntrinsicEmitter>();
        services.AddSingleton<GcHandleSetIntrinsicEmitter>();
        services.AddSingleton<GcHandleReleaseIntrinsicEmitter>();
        services.AddSingleton<GcHandleAddressIntrinsicEmitter>();
        services.AddSingleton<ObjectContainsReferencesIntrinsicEmitter>();
        services.AddSingleton<TypeRegistryIntrinsicEmitter>();
        services.AddSingleton<GcGetMetricIntrinsicEmitter>();
        services.AddSingleton<GcMetricIsSupportedIntrinsicEmitter>();
        services.AddSingleton<GcWaitForPendingFinalizersIntrinsicEmitter>();
        services.AddSingleton<GcRunQueuedFinalizersIntrinsicEmitter>();
        services.AddSingleton<ObjectIdentityHashIntrinsicEmitter>();
        services.AddSingleton<BoxedValueCloneIntrinsicEmitter>();
        services.AddSingleton<PreallocatedOutOfMemoryIntrinsicEmitter>();
        services.AddSingleton<DelegateCloneIntrinsicEmitter>();
        services.AddSingleton<RuntimeHelpersEqualsIntrinsicEmitter>();
        services.AddSingleton<RandomSeedIntrinsicEmitter>();
        services.AddSingleton<RecordReferenceWritesIntrinsicEmitter>();
        services.AddSingleton<GcObjectGenerationIntrinsicEmitter>();
        services.AddSingleton<GcCollectYoungIntrinsicEmitter>();
        services.AddSingleton<GcCollectWhenIdleIntrinsicEmitter>();
        services.AddSingleton<GcCollectWhenQuietIntrinsicEmitter>();
        services.AddSingleton<IStructComparisonPlanner, StructComparisonPlanner>();
        services.AddSingleton<IStructFieldMethodResolver, StructFieldMethodResolver>();
        services.AddSingleton<IValueTypeEqualityFieldPlanner,
            ValueTypeEqualityFieldPlanner>();
        services.AddSingleton<IStructFieldMethodCallEmitter, StructFieldMethodCallEmitter>();
        services.AddSingleton<ICoreLibraryMethods, CoreLibraryMethods>();
        services.AddSingleton<IValueTypeEqualsEmitter, ValueTypeEqualsEmitter>();
        services.AddSingleton<IValueTypeHashCodeEmitter, ValueTypeHashCodeEmitter>();
        services.AddSingleton<ValueTypeEqualsIntrinsicEmitter>();
        services.AddSingleton<ValueTypeGetHashCodeIntrinsicEmitter>();
        services.AddSingleton<SuppressFinalizeIntrinsicEmitter>();
        services.AddSingleton<ReRegisterForFinalizeIntrinsicEmitter>();
        services.AddSingleton<ReportUnobservedTaskExceptionIntrinsicEmitter>();
        services.AddSingleton<ReportDispatchMissIntrinsicEmitter>();
        services.AddSingleton<TrapIntrinsicEmitter>();
        services.AddSingleton<ExceptionDispatchPreservedIntrinsicEmitter>();
        services.AddSingleton<IsReferenceOrContainsReferencesIntrinsicEmitter>();
        services.AddSingleton<GetArrayDataReferenceIntrinsicEmitter>();
        services.AddSingleton<NativeIntegerSizeIntrinsicEmitter>();
        services.AddSingleton<JavaScriptHostIntrinsicEmitter>();
        services.AddSingleton<IsKnownConstantIntrinsicEmitter>();
        services.AddSingleton<ComponentReallocateIntrinsicEmitter>();
        services.AddSingleton<ComponentFreeIntrinsicEmitter>();
        services.AddSingleton<ComponentResourceHandleCreateIntrinsicEmitter>();
        services.AddSingleton<ComponentResourceHandleGetIntrinsicEmitter>();
        services.AddSingleton<ComponentResourceHandleReleaseIntrinsicEmitter>();
        services.AddSingleton<UnsafeAddIntrinsicEmitter>();
        services.AddSingleton<UnsafeAsIntrinsicEmitter>();
        services.AddSingleton<UnsafeAsRefIntrinsicEmitter>();
        services.AddSingleton<UnsafeAsRefManagedIntrinsicEmitter>();
        services.AddSingleton<NonZeroAddressIntrinsicEmitter>();
        services.AddSingleton<InBoundsIndexIntrinsicEmitter>();
        services.AddSingleton<UnsafeNullRefIntrinsicEmitter>();
        services.AddSingleton<UnsafeIsAddressGreaterThanIntrinsicEmitter>();
        services.AddSingleton<UnsafeSizeOfIntrinsicEmitter>();
        services.AddSingleton<UnsafeByteOffsetIntrinsicEmitter>();
        services.AddSingleton<UnsafeAddByteOffsetIntrinsicEmitter>();
        services.AddSingleton<UnsafeObjectAsIntrinsicEmitter>();
        services.AddSingleton<UnsafeUnboxIntrinsicEmitter>();
        services.AddSingleton<INativeMemoryAllocationEmitter,
            NativeMemoryAllocationEmitter>();
        services.AddSingleton<INativeMemoryReleaseEmitter,
            NativeMemoryReleaseEmitter>();
        services.AddSingleton<NativeMemoryAllocIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryReallocIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryFreeIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryAlignedAllocIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryAlignedReallocIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryAlignedFreeIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryClearIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryCopyIntrinsicEmitter>();
        services.AddSingleton<NativeMemoryFillIntrinsicEmitter>();
        services.AddSingleton<ArrayLoopFillIntrinsicEmitter>();
        services.AddSingleton<ArrayLoopCopyIntrinsicEmitter>();
        services.AddSingleton<ArrayLoopReductionIntrinsicEmitter>();
        services.AddSingleton<SingleToInt32BitsIntrinsicEmitter>();
        services.AddSingleton<Int32BitsToSingleIntrinsicEmitter>();
        services.AddSingleton<DoubleToInt64BitsIntrinsicEmitter>();
        services.AddSingleton<Int64BitsToDoubleIntrinsicEmitter>();
        services.AddSingleton<FloatingAbsoluteIntrinsicEmitter>();
        services.AddSingleton<FloatingCeilingIntrinsicEmitter>();
        services.AddSingleton<FloatingFloorIntrinsicEmitter>();
        services.AddSingleton<FloatingTruncateIntrinsicEmitter>();
        services.AddSingleton<FloatingRoundIntrinsicEmitter>();
        services.AddSingleton<FloatingSquareRootIntrinsicEmitter>();
        services.AddSingleton<FloatingBinaryIntrinsicEmitter>();
        services.AddSingleton<IntegerBitOperationIntrinsicEmitter>();
        services.AddSingleton<IntegerDivRemIntrinsicEmitter>();
        services.AddSingleton<IDivRemOperationReader, DivRemOperationReader>();
        services.AddSingleton<IDivRemGuardEmitter, DivRemGuardEmitter>();
        services.AddSingleton<IDivRemFrameResultEmitter, DivRemFrameResultEmitter>();
        services.AddSingleton<IDivRemPromotedResultEmitter, DivRemPromotedResultEmitter>();
        services.AddSingleton<ISimdVectorLaneGuard, SimdVectorLaneGuard>();
        services.AddSingleton<ISimdVectorDivisionChecks, SimdVectorDivisionChecks>();
        services.AddSingleton<SimdVectorAddSubtractIntrinsicEmitter>();
        services.AddSingleton<SimdVectorMinMaxIntrinsicEmitter>();
        services.AddSingleton(provider => new SimdVectorNativeMinMaxIntrinsicEmitter(
            provider.GetRequiredService<ISimdVectorLaneGuard>(),
            provider.GetRequiredService<SimdVectorMinMaxIntrinsicEmitter>()));
        services.AddSingleton<SimdVectorMultiplyIntrinsicEmitter>();
        services.AddSingleton<SimdVectorMultiplyAddEstimateIntrinsicEmitter>();
        services.AddSingleton<SimdVectorDivideIntrinsicEmitter>();
        services.AddSingleton<SimdVectorSquareRootIntrinsicEmitter>();
        services.AddSingleton<SimdVectorRoundingIntrinsicEmitter>();
        services.AddSingleton<SimdVectorNegateIntrinsicEmitter>();
        services.AddSingleton<SimdVectorAbsoluteIntrinsicEmitter>();
        services.AddSingleton<SimdVectorBitwiseIntrinsicEmitter>();
        services.AddSingleton<SimdVectorNotEqualsAllIntrinsicEmitter>();
        services.AddSingleton<SimdVectorExtractMostSignificantBitsIntrinsicEmitter>();
        services.AddSingleton<SimdVectorToScalarIntrinsicEmitter>();
        services.AddSingleton<SimdVectorSumIntrinsicEmitter>();
        services.AddSingleton<SimdVectorElementIntrinsicEmitter>();
        services.AddSingleton<SimdVectorHalfIntrinsicEmitter>();
        services.AddSingleton<SimdVectorCreationIntrinsicEmitter>();
        services.AddSingleton<SimdVectorLoadIntrinsicEmitter>();
        services.AddSingleton<SimdVectorStoreIntrinsicEmitter>();
        services.AddSingleton<SimdVectorPermutationIntrinsicEmitter>();
        services.AddSingleton<SimdVectorConvertIntrinsicEmitter>();
        services.AddSingleton<SimdVectorWidenIntrinsicEmitter>();
        services.AddSingleton<SimdVectorNarrowIntrinsicEmitter>();
        services.AddSingleton<SimdVectorNarrowSaturateIntrinsicEmitter>();
        services.AddSingleton<SimdVectorSaturatingArithmeticIntrinsicEmitter>();
        services.AddSingleton<SimdVectorReverseIntrinsicEmitter>();
        services.AddSingleton<SimdVectorIndicesIntrinsicEmitter>();
        services.AddSingleton<SimdVectorReinterpretIntrinsicEmitter>();
        services.AddSingleton(provider => PackedSimdIntrinsicEmitterFactory.Create(provider.GetRequiredService<IImplicitExceptionEmitter>()));
        services.AddSingleton<PackedSimdIsSupportedIntrinsicEmitter>();
        services.AddSingleton<RelaxedSimdIntrinsicEmitter>();
        services.AddSingleton<NumericsVectorBridgeIntrinsicEmitter>();
        services.AddSingleton<ObjectArrayDelegateAdapterIntrinsicEmitter>();
        services.AddSingleton<DelegateAdapter.IDelegateAdapterPlanReader, DelegateAdapter.DelegateAdapterPlanReader>();
        services.AddSingleton<DelegateAdapter.IDelegateAdapterUnsupportedEmitter, DelegateAdapter.DelegateAdapterUnsupportedEmitter>();
        services.AddSingleton<DelegateAdapter.IDelegateAdapterAllocationEmitter, DelegateAdapter.DelegateAdapterAllocationEmitter>();
        services.AddSingleton<DelegateAdapter.IDelegateAdapterFieldsEmitter, DelegateAdapter.DelegateAdapterFieldsEmitter>();
        services.AddSingleton<MemberExecutionIntrinsicEmitter>();
        services.AddSingleton<MemberExecution.IMemberExecutionPlanValidator, MemberExecution.MemberExecutionPlanValidator>();
        services.AddSingleton<MemberExecution.IMemberReferenceCheckEmitter, MemberExecution.MemberReferenceCheckEmitter>();
        services.AddSingleton<MemberExecution.IBoxPayloadAddressEmitter, MemberExecution.BoxPayloadAddressEmitter>();
        services.AddSingleton<MemberExecution.IMemberFieldLocationEmitter, MemberExecution.MemberFieldLocationEmitter>();
        services.AddSingleton<MemberExecution.IMemberObjectAllocator, MemberExecution.MemberObjectAllocator>();
        services.AddSingleton<MemberExecution.IMemberResultBoxEmitter, MemberExecution.MemberResultBoxEmitter>();
        services.AddSingleton<MemberExecution.IMemberNullableResultEmitter, MemberExecution.MemberNullableResultEmitter>();
        services.AddSingleton<MemberExecution.IMemberArgumentSlotEmitter, MemberExecution.MemberArgumentSlotEmitter>();
        services.AddSingleton<MemberExecution.IMemberNullableArgumentEmitter, MemberExecution.MemberNullableArgumentEmitter>();
        services.AddSingleton<MemberExecution.IMemberArgumentEmitter, MemberExecution.MemberArgumentEmitter>();
        services.AddSingleton<MemberExecution.IMemberArgumentCountCheckEmitter, MemberExecution.MemberArgumentCountCheckEmitter>();
        services.AddSingleton<MemberExecution.IMemberMethodCaseEmitter, MemberExecution.MemberMethodCaseEmitter>();
        services.AddSingleton<MemberExecution.IMemberFieldReadCaseEmitter, MemberExecution.MemberFieldReadCaseEmitter>();
        services.AddSingleton<MemberExecution.IMemberFieldWriteCaseEmitter, MemberExecution.MemberFieldWriteCaseEmitter>();
        services.AddDynamicArguments();
        services.AddSingleton<DelegateDynamicInvokeIntrinsicEmitter>();

        services.AddSingleton<IEnumStorageResolver, EnumStorageResolver>();
        services.AddSingleton<IEnumNullCheckEmitter, EnumNullCheckEmitter>();
        services.AddSingleton<ITypeObjectIdReader, TypeObjectIdReader>();
        services.AddSingleton<IEnumTypeArgumentValidator, EnumTypeArgumentValidator>();
        services.AddSingleton<NullableGetUnderlyingTypeIntrinsicEmitter>();
        services.AddSingleton<IEnumValuePairEmitter, EnumValuePairEmitter>();
        services.AddSingleton<IEnumEqualsEmitter, EnumEqualsEmitter>();
        services.AddSingleton<IEnumHashCodeEmitter, EnumHashCodeEmitter>();
        services.AddSingleton<IEnumCompareToEmitter, EnumCompareToEmitter>();
        services.AddSingleton<EnumEqualsIntrinsicEmitter>();
        services.AddSingleton<EnumGetHashCodeIntrinsicEmitter>();
        services.AddSingleton<EnumCompareToIntrinsicEmitter>();
        services.AddSingleton<IEnumTypeCodeEmitter, EnumTypeCodeEmitter>();
        services.AddSingleton<IEnumValueReturnEmitter, EnumValueReturnEmitter>();
        services.AddSingleton<EnumTypeCodeIntrinsicEmitter>();
        services.AddSingleton<IEnumHasFlagEmitter, EnumHasFlagEmitter>();
        services.AddSingleton<EnumHasFlagIntrinsicEmitter>();
        services.AddSingleton<IEnumGetNamesEmitter, EnumGetNamesEmitter>();
        services.AddSingleton<EnumGetNamesIntrinsicEmitter>();
        services.AddSingleton<IEnumGetNameEmitter, EnumGetNameEmitter>();
        services.AddSingleton<EnumGetNameIntrinsicEmitter>();
        services.AddSingleton<IEnumGetValuesEmitter, EnumGetValuesEmitter>();
        services.AddSingleton<EnumGetValuesIntrinsicEmitter>();
        services.AddSingleton<IEnumIsDefinedEmitter, EnumIsDefinedEmitter>();
        services.AddSingleton<EnumIsDefinedIntrinsicEmitter>();
        services.AddSingleton<IEnumValueBoxEmitter, EnumValueBoxEmitter>();
        services.AddSingleton<EnumGetMetadataIntrinsicEmitter>();
        services.AddSingleton<IEnumGetUnderlyingTypeEmitter, EnumGetUnderlyingTypeEmitter>();
        services.AddSingleton<EnumGetUnderlyingTypeIntrinsicEmitter>();
        services.AddSingleton<IEnumToStringEmitter, EnumToStringEmitter>();
        services.AddSingleton<EnumToStringIntrinsicEmitter>();
        services.AddSingleton<IEnumToObjectEmitter, EnumToObjectEmitter>();
        services.AddSingleton<EnumToObjectIntrinsicEmitter>();
        services.AddSingleton<IEnumConvertEmitter, EnumConvertEmitter>();
        services.AddSingleton<EnumConvertIntrinsicEmitter>();

        AddRegistration<StringLengthIntrinsicEmitter>(
            services, RuntimeIntrinsic.StringLength);
        AddRegistration<ArrayLengthIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayNativeLength);
        AddRegistration<ArrayRankIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayRank);
        AddRegistration<ArrayGetLengthIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayGetLength);
        AddRegistration<ArrayGetLowerBoundIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayGetLowerBound);
        AddRegistration<ArrayElementTypeIntrinsicEmitter>(services, RuntimeIntrinsic.ArrayElementType);
        AddRegistration<ArrayPrimitiveElementTypeIntrinsicEmitter>(services, RuntimeIntrinsic.ArrayPrimitiveElementType);
        AddRegistration<AllocateUninitializedArrayIntrinsicEmitter>(services, RuntimeIntrinsic.AllocateUninitializedArray);
        AddRegistration<ArraySetValueIntrinsicEmitter>(services, RuntimeIntrinsic.ArraySetValue);
        AddRegistration<ArrayCreateInstanceIntrinsicEmitter>(services, RuntimeIntrinsic.ArrayCreateInstance);
        AddRegistration<ArrayCreateSharedInstanceIntrinsicEmitter>(services, RuntimeIntrinsic.ArrayCreateSharedInstance);
        AddRegistrations<ArrayCreateRectangularInstanceIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayCreateRectangularInstance, RuntimeIntrinsic.ArrayCreateBoundedInstance);
        AddRegistration<RunClassConstructorIntrinsicEmitter>(services, RuntimeIntrinsic.RunClassConstructor);
        AddRegistration<AllocateUninitializedObjectIntrinsicEmitter>(
            services, RuntimeIntrinsic.AllocateUninitializedObject);
        AddRegistration<StructMarshallingDataIntrinsicEmitter>(services, RuntimeIntrinsic.StructMarshallingData);
        AddRegistration<StructMarshallingDataIntrinsicEmitter>(services, RuntimeIntrinsic.StructMarshallingFieldNames);
        AddRegistration<ObjectCloneIntrinsicEmitter>(services, RuntimeIntrinsic.ObjectClone);
        AddRegistration<ArrayGetValueIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayGetValue);
        AddRegistration<ArrayCopyIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayCopy);
        AddRegistration<ArrayClearIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayClear);
        AddRegistration<ArrayCloneIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayClone);
        AddRegistration<ArrayCloneRangeIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayCloneRange);
        AddRegistration<StringCharacterAtIntrinsicEmitter>(
            services, RuntimeIntrinsic.StringCharacterAt);
        AddRegistration<StringLiteralsStartIntrinsicEmitter>(services, RuntimeIntrinsic.StringLiteralsStart);
        AddRegistration<StringLiteralsEndIntrinsicEmitter>(services, RuntimeIntrinsic.StringLiteralsEnd);
        AddRegistration<StringGetRawDataReferenceIntrinsicEmitter>(
            services, RuntimeIntrinsic.StringGetRawDataReference);
        AddRegistration<StringEqualsOrdinalIntrinsicEmitter>(
            services, RuntimeIntrinsic.StringEqualsOrdinal);
        AddRegistration<StringAllocateIntrinsicEmitter>(
            services, RuntimeIntrinsic.StringAllocate);
        AddRegistration<JSObjectDisposeIntrinsicEmitter>(
            services, RuntimeIntrinsic.JSObjectDispose);
        AddRegistration<JSSubscriptionDisposeIntrinsicEmitter>(
            services, RuntimeIntrinsic.JSSubscriptionDispose);
        AddRegistration<GcCollectIntrinsicEmitter>(services, RuntimeIntrinsic.GcCollect);
        AddRegistration<WeakHandleCreateIntrinsicEmitter>(services, RuntimeIntrinsic.WeakHandleCreate);
        AddRegistration<WeakHandleGetIntrinsicEmitter>(services, RuntimeIntrinsic.WeakHandleGet);
        AddRegistration<WeakHandleSetIntrinsicEmitter>(services, RuntimeIntrinsic.WeakHandleSet);
        AddRegistration<WeakHandleReleaseIntrinsicEmitter>(services, RuntimeIntrinsic.WeakHandleRelease);
        AddRegistration<EphemeronHandleCreateIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.EphemeronHandleCreate);
        AddRegistration<EphemeronHandleGetKeyIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.EphemeronHandleGetKey);
        AddRegistration<EphemeronHandleGetValueIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.EphemeronHandleGetValue);
        AddRegistration<EphemeronHandleSetTargetToNullIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.EphemeronHandleSetTargetToNull);
        AddRegistration<EphemeronHandleSetValueIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.EphemeronHandleSetValue);
        AddRegistration<EphemeronHandleReleaseIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.EphemeronHandleRelease);
        AddRegistration<StackTraceRegisterSymbolIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.StackTraceRegisterSymbol);
        AddRegistration<GcHandleCreateIntrinsicEmitter>(services, RuntimeIntrinsic.GcHandleCreate);
        AddRegistration<GcHandleGetIntrinsicEmitter>(services, RuntimeIntrinsic.GcHandleGet);
        AddRegistration<GcHandleSetIntrinsicEmitter>(services, RuntimeIntrinsic.GcHandleSet);
        AddRegistration<GcHandleReleaseIntrinsicEmitter>(services, RuntimeIntrinsic.GcHandleRelease);
        AddRegistration<GcHandleAddressIntrinsicEmitter>(services, RuntimeIntrinsic.GcHandleAddress);
        AddRegistration<ObjectContainsReferencesIntrinsicEmitter>(services, RuntimeIntrinsic.ObjectContainsReferences);
        AddRegistration<RecordReferenceWritesIntrinsicEmitter>(services, RuntimeIntrinsic.RecordReferenceWrites);
        AddRegistration<GcObjectGenerationIntrinsicEmitter>(services, RuntimeIntrinsic.GcObjectGeneration);
        AddRegistration<GcCollectYoungIntrinsicEmitter>(services, RuntimeIntrinsic.GcCollectYoung);
        AddRegistration<GcCollectWhenIdleIntrinsicEmitter>(services, RuntimeIntrinsic.GcCollectWhenIdle);
        AddRegistration<GcCollectWhenQuietIntrinsicEmitter>(services, RuntimeIntrinsic.GcCollectWhenQuiet);
        AddRegistration<StructMarshallingConstructIntrinsicEmitter>(services, RuntimeIntrinsic.StructMarshallingConstruct);
        AddRegistration<StructMarshallingObjectStartIntrinsicEmitter>(
            services, RuntimeIntrinsic.StructMarshallingObjectStart);
        AddRegistration<TypeRegistryIntrinsicEmitter>(services, RuntimeIntrinsic.TypeBaseId);
        AddRegistration<TypeRegistryIntrinsicEmitter>(services, RuntimeIntrinsic.TypeIsAssignable);
        AddRegistration<GcGetMetricIntrinsicEmitter>(services, RuntimeIntrinsic.GcGetMetric);
        AddRegistration<GcMetricIsSupportedIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.GcMetricIsSupported);
        AddRegistration<GcWaitForPendingFinalizersIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.GcWaitForPendingFinalizers);
        AddRegistration<GcRunQueuedFinalizersIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.GcRunQueuedFinalizers);
        AddRegistration<ObjectIdentityHashIntrinsicEmitter>(services, RuntimeIntrinsic.ObjectIdentityHash);
        AddRegistration<BoxedValueCloneIntrinsicEmitter>(
            services, RuntimeIntrinsic.BoxedValueClone);
        AddRegistration<PreallocatedOutOfMemoryIntrinsicEmitter>(
            services, RuntimeIntrinsic.PreallocatedOutOfMemoryException);
        AddRegistration<DelegateCloneIntrinsicEmitter>(
            services, RuntimeIntrinsic.DelegateClone);
        AddRegistration<RuntimeHelpersEqualsIntrinsicEmitter>(
            services, RuntimeIntrinsic.RuntimeHelpersEquals);
        AddRegistration<RandomSeedIntrinsicEmitter>(services, RuntimeIntrinsic.RandomSeed);
        AddRegistration<ValueTypeEqualsIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.ValueTypeEquals);
        AddRegistration<ValueTypeGetHashCodeIntrinsicEmitter>(
            services,
            RuntimeIntrinsic.ValueTypeGetHashCode);
        AddRegistration<SuppressFinalizeIntrinsicEmitter>(
            services, RuntimeIntrinsic.SuppressFinalize);
        AddRegistration<ReRegisterForFinalizeIntrinsicEmitter>(
            services, RuntimeIntrinsic.ReRegisterForFinalize);
        AddRegistration<ExceptionDispatchPreservedIntrinsicEmitter>(
            services, RuntimeIntrinsic.ExceptionDispatchPreserved);
        AddRegistration<ReportUnobservedTaskExceptionIntrinsicEmitter>(
            services, RuntimeIntrinsic.ReportUnobservedTaskException);
        AddRegistration<ReportDispatchMissIntrinsicEmitter>(services, RuntimeIntrinsic.ReportDispatchMiss);
        AddRegistration<TrapIntrinsicEmitter>(services, RuntimeIntrinsic.Trap);
        AddRegistration<IsReferenceOrContainsReferencesIntrinsicEmitter>(
            services, RuntimeIntrinsic.IsReferenceOrContainsReferences);
        AddRegistration<GetArrayDataReferenceIntrinsicEmitter>(
            services, RuntimeIntrinsic.GetArrayDataReference);
        AddRegistration<NullableGetUnderlyingTypeIntrinsicEmitter>(
            services, RuntimeIntrinsic.NullableGetUnderlyingType);
        AddRegistration<NativeIntegerSizeIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeIntegerSize);
        AddRegistration<JavaScriptHostIntrinsicEmitter>(
            services, RuntimeIntrinsic.JavaScriptHost);
        AddRegistration<IsKnownConstantIntrinsicEmitter>(
            services, RuntimeIntrinsic.IsKnownConstant);
        AddRegistration<ComponentReallocateIntrinsicEmitter>(
            services, RuntimeIntrinsic.ComponentReallocate);
        AddRegistration<ComponentFreeIntrinsicEmitter>(
            services, RuntimeIntrinsic.ComponentFree);
        AddRegistration<ComponentResourceHandleCreateIntrinsicEmitter>(
            services, RuntimeIntrinsic.ComponentResourceHandleCreate);
        AddRegistration<ComponentResourceHandleGetIntrinsicEmitter>(
            services, RuntimeIntrinsic.ComponentResourceHandleGet);
        AddRegistration<ComponentResourceHandleReleaseIntrinsicEmitter>(
            services, RuntimeIntrinsic.ComponentResourceHandleRelease);
        AddRegistration<UnsafeAddIntrinsicEmitter>(services, RuntimeIntrinsic.UnsafeAdd);
        AddRegistration<UnsafeAsIntrinsicEmitter>(services, RuntimeIntrinsic.UnsafeAs);
        AddRegistration<UnsafeAsRefIntrinsicEmitter>(services, RuntimeIntrinsic.UnsafeAsRef);
        AddRegistration<UnsafeAsRefManagedIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeAsRefManaged);
        AddRegistration<NonZeroAddressIntrinsicEmitter>(
            services, RuntimeIntrinsic.NonZeroAddress);
        AddRegistration<InBoundsIndexIntrinsicEmitter>(
            services, RuntimeIntrinsic.InBoundsIndex);
        AddRegistration<UnsafeNullRefIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeNullRef);
        AddRegistration<UnsafeIsAddressGreaterThanIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeIsAddressGreaterThan);
        AddRegistration<UnsafeSizeOfIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeSizeOf);
        AddRegistration<UnsafeByteOffsetIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeByteOffset);
        AddRegistration<UnsafeAddByteOffsetIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeAddByteOffset);
        AddRegistration<UnsafeObjectAsIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeObjectAs);
        AddRegistration<UnsafeUnboxIntrinsicEmitter>(
            services, RuntimeIntrinsic.UnsafeUnbox);
        AddRegistration<NativeMemoryAllocIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryAlloc);
        AddRegistration<NativeMemoryReallocIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryRealloc);
        AddRegistration<NativeMemoryFreeIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryFree);
        AddRegistration<NativeMemoryAlignedAllocIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryAlignedAlloc);
        AddRegistration<NativeMemoryAlignedReallocIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryAlignedRealloc);
        AddRegistration<NativeMemoryAlignedFreeIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryAlignedFree);
        AddRegistration<NativeMemoryClearIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryClear);
        AddRegistration<NativeMemoryCopyIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryCopy);
        AddRegistration<NativeMemoryFillIntrinsicEmitter>(
            services, RuntimeIntrinsic.NativeMemoryFill);
        AddRegistration<ArrayLoopFillIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopFill);
        AddRegistration<ArrayLoopCopyIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopCopy);
        AddRegistration<ArrayLoopFillIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopFillInBounds);
        AddRegistration<ArrayLoopCopyIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopCopyInBounds);
        AddRegistration<ArrayLoopReductionIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopXor);
        AddRegistration<ArrayLoopReductionIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopOr);
        AddRegistration<ArrayLoopReductionIntrinsicEmitter>(
            services, RuntimeIntrinsic.ArrayLoopAnd);
        AddRegistration<SingleToInt32BitsIntrinsicEmitter>(
            services, RuntimeIntrinsic.SingleToInt32Bits);
        AddRegistration<Int32BitsToSingleIntrinsicEmitter>(
            services, RuntimeIntrinsic.Int32BitsToSingle);
        AddRegistration<DoubleToInt64BitsIntrinsicEmitter>(
            services, RuntimeIntrinsic.DoubleToInt64Bits);
        AddRegistration<Int64BitsToDoubleIntrinsicEmitter>(
            services, RuntimeIntrinsic.Int64BitsToDouble);
        AddRegistration<FloatingAbsoluteIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingAbsolute);
        AddRegistration<FloatingCeilingIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingCeiling);
        AddRegistration<FloatingFloorIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingFloor);
        AddRegistration<FloatingTruncateIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingTruncate);
        AddRegistration<FloatingRoundIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingRound);
        AddRegistration<FloatingSquareRootIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingSquareRoot);
        AddRegistration<FloatingBinaryIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingCopySign);
        AddRegistration<FloatingBinaryIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingMaximum);
        AddRegistration<FloatingBinaryIntrinsicEmitter>(
            services, RuntimeIntrinsic.FloatingMinimum);
        AddRegistration<IntegerBitOperationIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerLeadingZeroCount);
        AddRegistration<IntegerBitOperationIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerLog2);
        AddRegistration<IntegerBitOperationIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerPopulationCount);
        AddRegistration<IntegerBitOperationIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerTrailingZeroCount);
        AddRegistration<IntegerBitOperationIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerRotateLeft);
        AddRegistration<IntegerBitOperationIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerRotateRight);
        AddRegistration<IntegerDivRemIntrinsicEmitter>(
            services, RuntimeIntrinsic.IntegerDivRem);
        // Vector128<T> and Vector<T>: one strategy per family of operations.
        AddRegistrations<SimdVectorAddSubtractIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdAdd, RuntimeIntrinsic.SimdSubtract);
        AddRegistrations<SimdVectorMinMaxIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdMinimum, RuntimeIntrinsic.SimdMaximum);
        AddRegistrations<SimdVectorNativeMinMaxIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdMinimumNative, RuntimeIntrinsic.SimdMaximumNative);
        AddRegistration<SimdVectorMultiplyIntrinsicEmitter>(services, RuntimeIntrinsic.SimdMultiply);
        AddRegistration<SimdVectorMultiplyAddEstimateIntrinsicEmitter>(services, RuntimeIntrinsic.SimdMultiplyAddEstimate);
        AddRegistration<SimdVectorDivideIntrinsicEmitter>(services, RuntimeIntrinsic.SimdDivide);
        AddRegistration<SimdVectorSquareRootIntrinsicEmitter>(services, RuntimeIntrinsic.SimdSquareRoot);
        AddRegistrations<SimdVectorRoundingIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdFloor, RuntimeIntrinsic.SimdCeiling, RuntimeIntrinsic.SimdTruncate,
            RuntimeIntrinsic.SimdRound);
        AddRegistration<SimdVectorNegateIntrinsicEmitter>(services, RuntimeIntrinsic.SimdNegate);
        AddRegistration<SimdVectorAbsoluteIntrinsicEmitter>(services, RuntimeIntrinsic.SimdAbsolute);
        AddRegistrations<SimdVectorBitwiseIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdBitwiseAnd, RuntimeIntrinsic.SimdBitwiseOr, RuntimeIntrinsic.SimdExclusiveOr,
            RuntimeIntrinsic.SimdAndNot, RuntimeIntrinsic.SimdOnesComplement, RuntimeIntrinsic.SimdShiftLeft,
            RuntimeIntrinsic.SimdShiftRightArithmetic, RuntimeIntrinsic.SimdShiftRightLogical,
            RuntimeIntrinsic.SimdConditionalSelect);
        AddMaskComparison(services, RuntimeIntrinsic.SimdEquals, SimdComparison.Equal);
        AddMaskComparison(services, RuntimeIntrinsic.SimdLessThan, SimdComparison.LessThan);
        AddMaskComparison(services, RuntimeIntrinsic.SimdGreaterThan, SimdComparison.GreaterThan);
        AddMaskComparison(services, RuntimeIntrinsic.SimdLessThanOrEqual, SimdComparison.LessOrEqual);
        AddMaskComparison(services, RuntimeIntrinsic.SimdGreaterThanOrEqual, SimdComparison.GreaterOrEqual);
        AddComparison(services, RuntimeIntrinsic.SimdEqualsAll, new FixedSimdComparison(SimdComparison.Equal),
            (lanes, selector) => new SimdVectorAllComparisonIntrinsicEmitter(lanes, selector));
        AddComparison(services, RuntimeIntrinsic.SimdEqualsAny, new FixedSimdComparison(SimdComparison.Equal),
            (lanes, selector) => new SimdVectorAnyComparisonIntrinsicEmitter(lanes, selector));
        AddComparison(services, RuntimeIntrinsic.SimdCompareAll, new NamedSimdComparison(),
            (lanes, selector) => new SimdVectorAllComparisonIntrinsicEmitter(lanes, selector));
        AddComparison(services, RuntimeIntrinsic.SimdCompareAny, new NamedSimdComparison(),
            (lanes, selector) => new SimdVectorAnyComparisonIntrinsicEmitter(lanes, selector));
        AddRegistrations<SimdVectorNotEqualsAllIntrinsicEmitter>(services, RuntimeIntrinsic.SimdNotEqualsAll);
        AddRegistrations<SimdVectorExtractMostSignificantBitsIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdExtractMostSignificantBits);
        AddRegistrations<SimdVectorToScalarIntrinsicEmitter>(services, RuntimeIntrinsic.SimdToScalar);
        AddRegistrations<SimdVectorSumIntrinsicEmitter>(services, RuntimeIntrinsic.SimdSum);
        AddRegistrations<SimdVectorElementIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdGetElement, RuntimeIntrinsic.SimdWithElement);
        AddRegistrations<SimdVectorHalfIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdGetHalf, RuntimeIntrinsic.SimdWithHalf, RuntimeIntrinsic.SimdCreateFromHalves,
            RuntimeIntrinsic.SimdHalfToVector);
        AddRegistrations<SimdVectorCreationIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdCreateBroadcast, RuntimeIntrinsic.SimdCreateElements, RuntimeIntrinsic.SimdCreateScalar);
        AddRegistrations<SimdVectorLoadIntrinsicEmitter>(services, RuntimeIntrinsic.SimdLoad);
        AddRegistrations<SimdVectorStoreIntrinsicEmitter>(services, RuntimeIntrinsic.SimdStore);
        AddRegistrations<SimdVectorPermutationIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdShuffle, RuntimeIntrinsic.SimdPermute);
        AddRegistration<SimdVectorReverseIntrinsicEmitter>(services, RuntimeIntrinsic.SimdReverse);
        AddRegistration<SimdVectorIndicesIntrinsicEmitter>(services, RuntimeIntrinsic.SimdIndices);
        AddRegistration<SimdVectorConvertIntrinsicEmitter>(services, RuntimeIntrinsic.SimdConvert);
        AddRegistrations<SimdVectorWidenIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdWidenLower, RuntimeIntrinsic.SimdWidenUpper);
        AddRegistration<SimdVectorNarrowIntrinsicEmitter>(services, RuntimeIntrinsic.SimdNarrow);
        AddRegistration<SimdVectorNarrowSaturateIntrinsicEmitter>(services, RuntimeIntrinsic.SimdNarrowSaturate);
        AddRegistrations<SimdVectorSaturatingArithmeticIntrinsicEmitter>(services,
            RuntimeIntrinsic.SimdAddSaturate, RuntimeIntrinsic.SimdSubtractSaturate);
        AddRegistration<SimdVectorReinterpretIntrinsicEmitter>(services, RuntimeIntrinsic.SimdReinterpret);
        AddRegistration<PackedSimdIsSupportedIntrinsicEmitter>(services, RuntimeIntrinsic.PackedSimdIsSupported);
        AddRegistration<PackedSimdIntrinsicEmitter>(services, RuntimeIntrinsic.PackedSimdInstruction);
        AddRegistration<RelaxedSimdIntrinsicEmitter>(services, RuntimeIntrinsic.RelaxedSimdInstruction);
        AddRegistration<NumericsVectorBridgeIntrinsicEmitter>(services, RuntimeIntrinsic.NumericsToVector128);
        AddRegistration<NumericsVectorBridgeIntrinsicEmitter>(services, RuntimeIntrinsic.NumericsFromVector128);
        AddRegistration<ObjectArrayDelegateAdapterIntrinsicEmitter>(
            services, RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate);
        AddRegistration<MemberExecutionIntrinsicEmitter>(
            services, RuntimeIntrinsic.MemberExecuteMethod);
        AddRegistration<DelegateDynamicInvokeIntrinsicEmitter>(
            services, RuntimeIntrinsic.DelegateDynamicInvoke);
        AddRegistration<MemberExecutionIntrinsicEmitter>(
            services, RuntimeIntrinsic.MemberReadField);
        AddRegistration<MemberExecutionIntrinsicEmitter>(
            services, RuntimeIntrinsic.MemberWriteField);
        AddRegistration<EnumEqualsIntrinsicEmitter>(services, RuntimeIntrinsic.EnumEquals);
        AddRegistration<EnumGetHashCodeIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetHashCode);
        AddRegistration<EnumCompareToIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumCompareTo);
        AddRegistration<EnumTypeCodeIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetTypeCode);
        AddRegistration<EnumHasFlagIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumHasFlag);
        AddRegistration<EnumGetNamesIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetNames);
        AddRegistration<EnumGetNameIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetName);
        AddRegistration<EnumGetValuesIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetValues);
        AddRegistration<EnumIsDefinedIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumIsDefined);
        AddRegistration<EnumGetMetadataIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetMetadata);
        AddRegistration<EnumGetUnderlyingTypeIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumGetUnderlyingType);
        AddRegistration<EnumToStringIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumToString);
        AddRegistration<EnumToStringIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumFormat);
        AddRegistration<EnumToObjectIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumToObject);
        AddRegistration<EnumConvertIntrinsicEmitter>(
            services, RuntimeIntrinsic.EnumConvert);

        services.TryAddSingleton<IRuntimeAllocationSafepointClassifier,
            RuntimeAllocationSafepointClassifier>();
        services.AddSingleton<IRuntimeIntrinsicEmitterRegistry,
            RuntimeIntrinsicEmitterRegistry>();
        services.AddSingleton<ICollectingRuntimeImportResolver, CollectingRuntimeImports>();
        services.AddSingleton<ISafepointCheckedWriterFactory, SafepointCheckedWriterFactory>();
        services.AddSingleton<RuntimeIntrinsicCallEmitter>();
        services.AddSingleton<RootPublicationEmitter>();
        services.AddSingleton<IRootSlotBinder, RootSlotBinder>();
        services.AddSingleton<IStoredRootSlotSelector, StoredRootSlotSelector>();
        services.AddSingleton<IRootFrameEntryEmitter, RootFrameEntryEmitter>();
        services.AddSingleton<IRootSlotStoreEmitter, RootSlotStoreEmitter>();
        services.AddSingleton<IRootValueEmitter, RootValueEmitter>();
        services.AddSingleton<IPromotedRootLaneFinder, PromotedRootLaneFinder>();
        services.AddSingleton<ICallArgumentLaneFinder, CallArgumentLaneFinder>();
        services.AddSingleton<IRootSourceValueEmitter, RootSourceValueEmitter>();
        services.AddSingleton<IRootSourceLocalFinder, RootSourceLocalFinder>();
        services.AddSingleton<IRootPublicationEmitter>(provider =>
            provider.GetRequiredService<RootPublicationEmitter>());
        return services;
    }

    private static void AddRegistrations<TEmitter>(
        IServiceCollection services,
        params RuntimeIntrinsic[] intrinsics)
        where TEmitter : class, IRuntimeIntrinsicEmitter
    {
        foreach (var intrinsic in intrinsics)
        {
            AddRegistration<TEmitter>(services, intrinsic);
        }
    }

    private static void AddMaskComparison(IServiceCollection services, RuntimeIntrinsic intrinsic, SimdComparison comparison) =>
        AddComparison(services, intrinsic, new FixedSimdComparison(comparison),
            (lanes, selector) => new SimdVectorMaskComparisonIntrinsicEmitter(lanes, selector));

    // A vector comparison emitter is made per key: the same emitter class serves several keys, each with its own comparison.
    private static void AddComparison(
        IServiceCollection services,
        RuntimeIntrinsic intrinsic,
        ISimdComparisonSelector selector,
        Func<ISimdVectorLaneGuard, ISimdComparisonSelector, IRuntimeIntrinsicEmitter> create) =>
        services.AddSingleton<RuntimeIntrinsicEmitterRegistration>(provider =>
            new RuntimeIntrinsicEmitterRegistration(
                intrinsic,
                create(provider.GetRequiredService<ISimdVectorLaneGuard>(), selector)));

    private static void AddRegistration<TEmitter>(
        IServiceCollection services,
        RuntimeIntrinsic intrinsic)
        where TEmitter : class, IRuntimeIntrinsicEmitter =>
        services.AddSingleton<RuntimeIntrinsicEmitterRegistration>(provider =>
            new RuntimeIntrinsicEmitterRegistration(
                intrinsic,
                provider.GetRequiredService<TEmitter>()));
}
