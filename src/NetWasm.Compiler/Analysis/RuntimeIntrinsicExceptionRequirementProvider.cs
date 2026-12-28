// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class RuntimeIntrinsicExceptionRequirementProvider(
    IRuntimeIntrinsicRegistry intrinsics) :
    IRuntimeIntrinsicExceptionRequirementProvider
{
    private static readonly ReachabilityExceptionRequirement NotSupported =
        new(ManagedExceptionKind.NotSupported, "System.NotSupportedException");
    private static readonly ReachabilityExceptionRequirement NullReference =
        new(ManagedExceptionKind.NullReference, "System.NullReferenceException");
    private static readonly ReachabilityExceptionRequirement IndexOutOfRange =
        new(ManagedExceptionKind.IndexOutOfRange, "System.IndexOutOfRangeException");
    private static readonly ReachabilityExceptionRequirement OutOfMemory =
        new(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException");
    private static readonly ReachabilityExceptionRequirement ArgumentNull =
        new(ManagedExceptionKind.ArgumentNull, "System.ArgumentNullException");
    private static readonly ReachabilityExceptionRequirement Argument =
        new(ManagedExceptionKind.Argument, "System.ArgumentException");
    private static readonly ReachabilityExceptionRequirement InvalidCast =
        new(ManagedExceptionKind.InvalidCast, "System.InvalidCastException");
    private static readonly ReachabilityExceptionRequirement Overflow =
        new(ManagedExceptionKind.Overflow, "System.OverflowException");
    private static readonly ReachabilityExceptionRequirement DivideByZero =
        new(ManagedExceptionKind.DivideByZero, "System.DivideByZeroException");
    private static readonly ReachabilityExceptionRequirement InvalidOperation =
        new(ManagedExceptionKind.InvalidOperation, "System.InvalidOperationException");
    private static readonly ReachabilityExceptionRequirement ArgumentOutOfRange =
        new(ManagedExceptionKind.ArgumentOutOfRange, "System.ArgumentOutOfRangeException");

    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));

    public ImmutableArray<ReachabilityExceptionRequirement> Discover(
        MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!_intrinsics.TryGetIntrinsic(method.Key, out var intrinsic))
        {
            return [];
        }

        return intrinsic switch
        {
            RuntimeIntrinsic.StringLength or
            RuntimeIntrinsic.ArrayNativeLength or
            RuntimeIntrinsic.ArrayRank or
            RuntimeIntrinsic.ArrayPrimitiveElementType or
            RuntimeIntrinsic.JSObjectDispose or
            RuntimeIntrinsic.JSSubscriptionDispose or
            RuntimeIntrinsic.GetArrayDataReference or
            RuntimeIntrinsic.EnumEquals or
            RuntimeIntrinsic.EnumGetHashCode or
            RuntimeIntrinsic.EnumGetTypeCode => [NullReference],

            // The allocator checks a rectangular shape in CoreCLR's order (IRectangularArrayFailureEmitter).
            RuntimeIntrinsic.ArrayCreateRectangularInstance or RuntimeIntrinsic.ArrayCreateBoundedInstance or
                RuntimeIntrinsic.ArrayCreateSharedInstance => [OutOfMemory, Overflow, ArgumentOutOfRange],

            RuntimeIntrinsic.ArrayElementType or RuntimeIntrinsic.ArrayCreateInstance or
                RuntimeIntrinsic.AllocateUninitializedObject or
                RuntimeIntrinsic.StringAllocate => [OutOfMemory],
            // Throws nothing; it returns the OutOfMemoryException frozen in the image.
            RuntimeIntrinsic.PreallocatedOutOfMemoryException => [OutOfMemory],

            RuntimeIntrinsic.AllocateUninitializedArray => [Overflow, OutOfMemory],

            RuntimeIntrinsic.NullableGetUnderlyingType => [ArgumentNull],

            RuntimeIntrinsic.ArrayGetLength or
            RuntimeIntrinsic.ArrayGetLowerBound or
            RuntimeIntrinsic.StringCharacterAt => [NullReference, IndexOutOfRange],

            RuntimeIntrinsic.ObjectClone => [NullReference, OutOfMemory],
            RuntimeIntrinsic.ArrayGetValue => [NullReference, OutOfMemory, NotSupported],

            RuntimeIntrinsic.MemberExecuteMethod =>
                [NullReference, OutOfMemory, InvalidCast, InvalidOperation],

            RuntimeIntrinsic.DelegateDynamicInvoke => [OutOfMemory, Argument],

            RuntimeIntrinsic.MemberReadField => [NullReference, OutOfMemory, InvalidCast],

            RuntimeIntrinsic.MemberWriteField => [NullReference, InvalidCast],

            RuntimeIntrinsic.NativeMemoryAlloc or
            RuntimeIntrinsic.NativeMemoryRealloc or
            RuntimeIntrinsic.NativeMemoryAlignedAlloc or
            RuntimeIntrinsic.NativeMemoryAlignedRealloc or
            RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate => [OutOfMemory],

            RuntimeIntrinsic.UnsafeUnbox => [NullReference, InvalidCast],

            RuntimeIntrinsic.EnumCompareTo => [NullReference, Argument],

            // HasFlag(null) throws ArgumentNullException, as Enum's own check does.
            RuntimeIntrinsic.EnumHasFlag => [NullReference, ArgumentNull, Argument],

            // GetValues allocates the array it fills, and throws when that allocation fails. A Type may also name an
            // enum of an open generic type, which has no values to make.
            RuntimeIntrinsic.EnumGetValues => method.GenericArity == 0
                ? [ArgumentNull, Argument, NotSupported, OutOfMemory]
                : [OutOfMemory],

            // A type argument may name no enum, and neither may a Type.
            RuntimeIntrinsic.EnumGetMetadata => method.GenericArity == 0 ? [ArgumentNull, Argument] : [Argument],

            RuntimeIntrinsic.DelegateClone => [InvalidCast, OutOfMemory],

            RuntimeIntrinsic.EnumGetNames or
            RuntimeIntrinsic.EnumGetName or
            RuntimeIntrinsic.EnumIsDefined when method.GenericArity == 0 =>
                [ArgumentNull, Argument],

            RuntimeIntrinsic.EnumGetUnderlyingType or
            RuntimeIntrinsic.EnumFormat or
            RuntimeIntrinsic.EnumToObject => [ArgumentNull, Argument],
            RuntimeIntrinsic.IntegerDivRem => DivRemRequirements(method),
            RuntimeIntrinsic.EnumConvert => ConvertRequirements(method),
            // A vector of an element type it does not support, as upstream.
            RuntimeIntrinsic.SimdGetElement or RuntimeIntrinsic.SimdWithElement =>
                [NotSupported, ArgumentOutOfRange],
            // Integer lanes divide one by one, as upstream's Scalar<T>.Divide.
            RuntimeIntrinsic.SimdDivide => [NotSupported, DivideByZero, Overflow],
            RuntimeIntrinsic.PackedSimdInstruction when
                PackedSimdInstructions.TryGet(method, out var instruction) &&
                instruction.Shape is PackedSimdShape.ExtractLane or PackedSimdShape.ReplaceLane or
                    PackedSimdShape.LoadLane or PackedSimdShape.StoreLane or PackedSimdShape.Shuffle =>
                [ArgumentOutOfRange],
            _ when RuntimeIntrinsicKinds.IsSimdVector(intrinsic) => [NotSupported],
            _ => [],
        };
    }

    private static ImmutableArray<ReachabilityExceptionRequirement> ConvertRequirements(
        MethodDefinitionModel method) => method.Name switch
        {
            "InternalToDateTime" or "System.IConvertible.ToDateTime" => [InvalidCast],
            "InternalToBoolean" or "System.IConvertible.ToBoolean" or
            "InternalToSingle" or "System.IConvertible.ToSingle" or
            "InternalToDouble" or "System.IConvertible.ToDouble" or
            "InternalToDecimal" or "System.IConvertible.ToDecimal" => [],
            // The enum's value may lie outside the integer type.
            _ => [Overflow],
        };

    private static ImmutableArray<ReachabilityExceptionRequirement> DivRemRequirements(
        MethodDefinitionModel method) =>
        method.Signature.ParameterSignatureTypes[0].CanonicalName is
            "primitive:i4" or "primitive:i8" or "primitive:nativeint"
                ? [DivideByZero, Overflow]
                : [DivideByZero];
}
