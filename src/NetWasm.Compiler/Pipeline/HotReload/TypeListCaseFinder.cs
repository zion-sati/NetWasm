// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The intrinsics that expand to a list of types an edit can add to. Those that list enums are not among them, since an edit that
// adds one is compiled whole, nor those that list members, which code asks for by name (AskedMember).
internal sealed class TypeListCaseFinder : ITypeCaseFinder
{
    public static FrozenDictionary<RuntimeIntrinsic, UnitTypeCaseReason> Reasons { get; } = new Dictionary<RuntimeIntrinsic, UnitTypeCaseReason>
    {
        [RuntimeIntrinsic.AllocateUninitializedObject] = UnitTypeCaseReason.UninitializedObjects,
        [RuntimeIntrinsic.RunClassConstructor] = UnitTypeCaseReason.StaticConstructors,
        [RuntimeIntrinsic.StructMarshallingData] = UnitTypeCaseReason.StructMarshalling,
        [RuntimeIntrinsic.StructMarshallingFieldNames] = UnitTypeCaseReason.StructMarshalling,
        [RuntimeIntrinsic.StructMarshallingConstruct] = UnitTypeCaseReason.StructMarshalling,
        [RuntimeIntrinsic.ArrayCreateInstance] = UnitTypeCaseReason.ValueArrays,
        [RuntimeIntrinsic.ArrayCreateRectangularInstance] = UnitTypeCaseReason.ValueArrays,
        [RuntimeIntrinsic.ArrayCreateBoundedInstance] = UnitTypeCaseReason.ValueArrays,
        [RuntimeIntrinsic.ArrayPrimitiveElementType] = UnitTypeCaseReason.ValueArrays,
        [RuntimeIntrinsic.ArrayCreateSharedInstance] = UnitTypeCaseReason.SharedArrays,
        [RuntimeIntrinsic.NullableGetUnderlyingType] = UnitTypeCaseReason.NullableTypes,
        [RuntimeIntrinsic.ArraySetValue] = UnitTypeCaseReason.NullableTypes,
        [RuntimeIntrinsic.ArrayGetValue] = UnitTypeCaseReason.ArrayElements,
        [RuntimeIntrinsic.DelegateClone] = UnitTypeCaseReason.DelegateTypes,
        [RuntimeIntrinsic.DelegateDynamicInvoke] = UnitTypeCaseReason.DelegateTypes,
        [RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate] = UnitTypeCaseReason.DelegateTypes,
    }.ToFrozenDictionary();

    public IEnumerable<TypeCase> Find(IReadOnlyList<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(intrinsics);
        var found = new List<TypeCase>();
        // Only CoreLib's own methods are intrinsics, so a token tells one, and each is asked for once.
        var reasons = new Dictionary<int, UnitTypeCaseReason?>();
        foreach (var method in methods)
        {
            foreach (var instruction in method.Body.Instructions)
            {
                if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual)) continue;
                var called = CilOperands.MethodKey(instruction.Operand);
                if (!CoreLibrary.Declares(called)) continue;
                if (!reasons.TryGetValue(called.MetadataToken, out var reason)) reasons.Add(called.MetadataToken, reason = ReasonOf(called, intrinsics));
                if (reason is { } listed) found.Add(new(listed, null, method.Method));
            }
        }

        return found;
    }

    private static UnitTypeCaseReason? ReasonOf(EntityKey called, IRuntimeIntrinsicRegistry intrinsics) =>
        intrinsics.TryGetIntrinsic(called, out var intrinsic) && Reasons.TryGetValue(intrinsic, out var reason) ? reason : null;
}
