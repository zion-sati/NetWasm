// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal static class ObjectInstructionServiceCollectionExtensions
{
    public static IServiceCollection AddWasmObjectInstructions(
        this IServiceCollection services)
    {
        services.AddSingleton<INullableTypeResolver, NullableTypeResolver>();
        services.AddSingleton<IObjectAllocationCallEmitter, ObjectAllocationCallEmitter>();
        services.AddSingleton<IArrayAllocationCallEmitter, ArrayAllocationCallEmitter>();
        services.AddSingleton<IAllocationFailureCheckEmitter, AllocationFailureCheckEmitter>();
        services.AddSingleton<IRunAllocationEmitter, RunAllocationEmitter>();
        services.AddSingleton<INullableBoxEmitter, NullableBoxEmitter>();
        services.AddSingleton<INullableStoreEmitter, NullableStoreEmitter>();
        services.AddSingleton<INullableFrameStoreEmitter, NullableFrameStoreEmitter>();
        services.AddSingleton<INullableUnboxAnyEmitter, NullableUnboxAnyEmitter>();
        services.AddSingleton<IBoxedValueTypeValidator, BoxedValueTypeValidator>();
        services.AddSingleton<IUnboxEmitter, BoxedValueUnboxEmitter>();
        services.AddSingleton<INativeIntegerConstructionEmitter,
            NativeIntegerConstructionEmitter>();
        services.AddInstructionCommandProvider<TypeMaterializationEmitter>();
        services.AddInstructionCommandProvider<MemberMaterializationEmitter>();
        services.AddSingleton<IArrayLengthAdapter, ArrayLengthAdapter>();
        services.AddSingleton<IArrayIndexAdapter, ArrayIndexAdapter>();
        services.AddSingleton<ArrayStores.IArrayStoreTypeTestEmitter, ArrayStores.RuntimeArrayStoreTypeTest>();
        services.AddInstructionCommandProvider<ArrayInstructionEmitter>();
        services.AddSingleton<IEvaluationStackLocalReader, EvaluationStackLocalReader>();
        services.AddSingleton<IBoundsProofReader, BoundsProofReader>();
        services.AddSingleton<IRectangularAddressSiteReader, RectangularAddressSiteReader>();
        services.AddSingleton<IConditionalExceptionEmitter, ConditionalExceptionEmitter>();
        services.AddSingleton<IArrayNullCheckEmitter, ArrayNullCheckEmitter>();
        services.AddSingleton<IReadonlyPrefixReader, ReadonlyPrefixReader>();
        services.AddSingleton<IElementTypeCheckEmitter, ElementTypeCheckEmitter>();
        services.AddSingleton<IElementSizeReader, ElementSizeReader>();
        services.AddSingleton<IArrayDataPointerEmitter, ArrayDataPointerEmitter>();
        services.AddSingleton<IScaledOffsetEmitter, ScaledOffsetEmitter>();
        services.AddSingleton<IRankOneIndexNormalizer, RankOneIndexNormalizer>();
        services.AddSingleton<IRankOneAddressEmitter, RankOneAddressEmitter>();
        services.AddSingleton<IRectangularShapeReader, RectangularShapeReader>();
        services.AddSingleton<IDimensionLengthEmitter, DimensionLengthEmitter>();
        services.AddSingleton<IDimensionIndexNormalizer, DimensionIndexNormalizer>();
        services.AddSingleton<IDimensionBoundsCheckEmitter, DimensionBoundsCheckEmitter>();
        services.AddSingleton<IRowMajorOffsetEmitter, RowMajorOffsetEmitter>();
        services.AddSingleton<IMultiDimensionAddressEmitter, MultiDimensionAddressEmitter>();
        services.AddSingleton<IRectangularArrayElementAddressEmitter,
            RectangularArrayElementAddressEmitter>();
        services.AddInstructionCommandProvider<RectangularArrayAllocationEmitter>();
        services.AddInstructionCommandProvider<RectangularArrayElementLoadEmitter>();
        services.AddInstructionCommandProvider<RectangularArrayElementStoreEmitter>();
        services.AddInstructionCommandProvider<
            RectangularArrayElementAddressInstructionEmitter>();
        services.AddInstructionCommandProvider<BoxingInstructionEmitter>();
        services.AddSingleton<ITypeRunFinder, TypeRunFinder>();
        services.AddSingleton<ITypeTestRunPlanner, TypeTestRunPlanner>();
        services.AddSingleton<ArrayStores.IArrayStoreRunPlanner, ArrayStores.ArrayStoreRunPlanner>();
        services.AddInstructionCommandProvider<TypeTestInstructionEmitter>();
        services.AddSingleton<ITypeTestEmitter>(provider =>
            provider.GetRequiredService<TypeTestInstructionEmitter>());
        services.AddInstructionCommandProvider<UnboxAnyInstructionEmitter>();
        services.AddSingleton<IDelegateTargetCheckSelector, DelegateTargetCheckSelector>();
        services.AddInstructionCommandProvider<ObjectConstructionEmitter>();
        return services;
    }
}
