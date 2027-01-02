// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal sealed class IntrinsicDemandReader : IIntrinsicDemandReader
{
    public RuntimeIntrinsicDemands Read(RuntimeIntrinsicDemands demands, MethodInstanceModel method, RuntimeIntrinsic? intrinsic)
    {
        ArgumentNullException.ThrowIfNull(method);
        return demands with
        {
            CreateArrays = demands.CreateArrays || intrinsic == RuntimeIntrinsic.ArrayCreateInstance,
            CreateRectangularArrays = demands.CreateRectangularArrays || intrinsic == RuntimeIntrinsic.ArrayCreateRectangularInstance,
            CreateBoundedArrays = demands.CreateBoundedArrays || intrinsic == RuntimeIntrinsic.ArrayCreateBoundedInstance,
            CreateSharedArrays = demands.CreateSharedArrays || intrinsic == RuntimeIntrinsic.ArrayCreateSharedInstance,
            MakeVectorTypes = demands.MakeVectorTypes ||
            ReachabilityMarkers.MakesArrayTypes(method) && method.Definition.Signature.ParameterTypes.IsEmpty,
            MakeRankedTypes = demands.MakeRankedTypes ||
            ReachabilityMarkers.MakesArrayTypes(method) && !method.Definition.Signature.ParameterTypes.IsEmpty,
            RunClassConstructors = demands.RunClassConstructors || intrinsic == RuntimeIntrinsic.RunClassConstructor,
            AllocateUninitialized = demands.AllocateUninitialized || intrinsic == RuntimeIntrinsic.AllocateUninitializedObject,
            MarshalStructures = demands.MarshalStructures ||
            intrinsic is RuntimeIntrinsic.StructMarshallingData or RuntimeIntrinsic.StructMarshallingFieldNames,
            StructMarshallingFieldNames = demands.StructMarshallingFieldNames ||
            intrinsic == RuntimeIntrinsic.StructMarshallingFieldNames,
            StructMarshallingConstruct = demands.StructMarshallingConstruct ||
            intrinsic == RuntimeIntrinsic.StructMarshallingConstruct,
            InspectNullable = demands.InspectNullable ||
            intrinsic is RuntimeIntrinsic.NullableGetUnderlyingType or RuntimeIntrinsic.ArraySetValue,
            EnumNames = demands.EnumNames || intrinsic == RuntimeIntrinsic.EnumGetNames,
            BoxEnums = demands.BoxEnums || intrinsic == RuntimeIntrinsic.EnumToObject,
            BoxArrayElements = demands.BoxArrayElements || intrinsic == RuntimeIntrinsic.ArrayGetValue,
            EnumValues = demands.EnumValues || intrinsic == RuntimeIntrinsic.EnumGetValues,
            TypeBasedEnumValues = demands.TypeBasedEnumValues ||
            intrinsic == RuntimeIntrinsic.EnumGetValues && method.MethodArguments.IsEmpty,
            EnumUnderlyingTypes = demands.EnumUnderlyingTypes || intrinsic == RuntimeIntrinsic.EnumGetUnderlyingType,
        };
    }
}
