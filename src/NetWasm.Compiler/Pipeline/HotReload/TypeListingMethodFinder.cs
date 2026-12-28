// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// The compiler writes some of CoreLib's intrinsics where they are called, as a list of the program's types of a kind: a new
// delegate type is one more case of a delegate's clone, a new enum one more of its names. Unboxing a number accepts every enum
// of that underlying type, so it lists them too, and so does Unsafe.Unbox. A delegate of a virtual method, or its address, is
// chosen from a list of the types that have the method, and a call through a pointer goes to one of a list of the methods with
// its signature. Not every type that is unboxed is a number and not every pointer is to a managed method, and such a method has a
// slot it does not need.
internal sealed class TypeListingMethodFinder : IEditDependentMethodFinder
{
    private static readonly FrozenSet<RuntimeIntrinsic> Listing = new[]
    {
        RuntimeIntrinsic.ArrayPrimitiveElementType, RuntimeIntrinsic.ArrayGetValue, RuntimeIntrinsic.ArraySetValue, RuntimeIntrinsic.ArrayCreateInstance,
        RuntimeIntrinsic.ArrayCreateRectangularInstance, RuntimeIntrinsic.ArrayCreateBoundedInstance, RuntimeIntrinsic.ArrayCreateSharedInstance,
        RuntimeIntrinsic.AllocateUninitializedObject, RuntimeIntrinsic.RunClassConstructor, RuntimeIntrinsic.StructMarshallingData,
        RuntimeIntrinsic.StructMarshallingFieldNames, RuntimeIntrinsic.StructMarshallingConstruct, RuntimeIntrinsic.DelegateClone,
        RuntimeIntrinsic.DelegateDynamicInvoke, RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate, RuntimeIntrinsic.MemberExecuteMethod,
        RuntimeIntrinsic.MemberReadField, RuntimeIntrinsic.MemberWriteField, RuntimeIntrinsic.NullableGetUnderlyingType,
        RuntimeIntrinsic.EnumEquals, RuntimeIntrinsic.EnumGetHashCode, RuntimeIntrinsic.EnumCompareTo, RuntimeIntrinsic.EnumGetTypeCode,
        RuntimeIntrinsic.EnumHasFlag, RuntimeIntrinsic.EnumGetNames, RuntimeIntrinsic.EnumGetName, RuntimeIntrinsic.EnumGetValues,
        RuntimeIntrinsic.EnumIsDefined, RuntimeIntrinsic.EnumGetMetadata, RuntimeIntrinsic.EnumGetUnderlyingType, RuntimeIntrinsic.EnumToString,
        RuntimeIntrinsic.EnumFormat, RuntimeIntrinsic.EnumToObject, RuntimeIntrinsic.EnumConvert, RuntimeIntrinsic.UnsafeUnbox,
    }.ToFrozenSet();

    public IReadOnlySet<string> Find(ReachableProgram program, IRuntimeIntrinsicRegistry intrinsics)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(intrinsics);
        return program.Methods.Values.Where(Lists).Select(static body => body.Method.CanonicalName)
            .Concat(program.ConstructedMethods.Where(method => Lists(method.Value)).Select(static method => method.Key))
            .ToHashSet(StringComparer.Ordinal);

        bool Lists(ManagedMethodBody body) => body.Body.Instructions.Any(instruction =>
            instruction.Operation is CilOperation.Unbox or CilOperation.UnboxAny or CilOperation.LoadVirtualFunction or CilOperation.CallIndirect ||
            instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic) && Listing.Contains(intrinsic));
    }
}
