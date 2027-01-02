// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Vector128<T> and Vector<T> are both 16 bytes in NetWasm. The operations here
// lower to Wasm SIMD for every element type the vectors support, so they need
// no managed body; everything else keeps its upstream software implementation.
internal static class SimdVectorIntrinsicClassifier
{
    private const string Vector128 = "System.Runtime.Intrinsics.Vector128";
    private const string Vector128OfT = "System.Runtime.Intrinsics.Vector128`1";
    private const string Vector = "System.Numerics.Vector";
    private const string VectorOfT = "System.Numerics.Vector`1";
    private const string Vector64 = "System.Runtime.Intrinsics.Vector64";
    private const string Vector64OfT = "System.Runtime.Intrinsics.Vector64`1";

    public static RuntimeIntrinsic? Classify(string declaringType, MethodDefinitionModel method)
    {
        if (!method.IsStatic)
        {
            return declaringType is Vector128OfT or VectorOfT && method.Name == "get_Item" &&
                method.Signature.ParameterSignatureTypes is [{ CanonicalName: "primitive:i4" }]
                    ? RuntimeIntrinsic.SimdGetElement
                    : null;
        }

        if (declaringType is Vector128OfT or VectorOfT)
        {
            return method.Name switch
            {
                "op_Addition" when Binary(method) => RuntimeIntrinsic.SimdAdd,
                "op_Subtraction" when Binary(method) => RuntimeIntrinsic.SimdSubtract,
                "op_Multiply" when Binary(method) || ByScalar(method) || ScalarBy(method) => RuntimeIntrinsic.SimdMultiply,
                "op_Division" when Binary(method) || ByScalar(method) => RuntimeIntrinsic.SimdDivide,
                "op_BitwiseAnd" when Binary(method) => RuntimeIntrinsic.SimdBitwiseAnd,
                "op_BitwiseOr" when Binary(method) => RuntimeIntrinsic.SimdBitwiseOr,
                "op_ExclusiveOr" when Binary(method) => RuntimeIntrinsic.SimdExclusiveOr,
                "op_OnesComplement" when Unary(method) => RuntimeIntrinsic.SimdOnesComplement,
                "op_UnaryNegation" when Unary(method) => RuntimeIntrinsic.SimdNegate,
                "op_Equality" when Predicate(method) => RuntimeIntrinsic.SimdEqualsAll,
                "op_Inequality" when Predicate(method) => RuntimeIntrinsic.SimdNotEqualsAll,
                "op_LeftShift" when Shift(method) => RuntimeIntrinsic.SimdShiftLeft,
                "op_RightShift" when Shift(method) => RuntimeIntrinsic.SimdShiftRightArithmetic,
                "get_Indices" when IsVector(method.Signature.ReturnSignatureType) => RuntimeIntrinsic.SimdIndices,
                "op_UnsignedRightShift" when Shift(method) => RuntimeIntrinsic.SimdShiftRightLogical,
                _ => null,
            };
        }

        // A Vector64 is one 64-bit lane of a Vector128, as .NET's JIT treats these named intrinsics.
        if (declaringType is Vector64)
        {
            return method.Name is "ToVector128" or "ToVector128Unsafe" && method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is [var half] && IsHalf(half) &&
                IsVector(method.Signature.ReturnSignatureType)
                    ? RuntimeIntrinsic.SimdHalfToVector
                    : null;
        }

        if (declaringType is not (Vector128 or Vector))
        {
            return null;
        }

        if (declaringType is Vector128 && NumericsBridge(method) is { } bridge)
        {
            return bridge;
        }

        return method.Name switch
        {
            "Add" when Binary(method) => RuntimeIntrinsic.SimdAdd,
            "Subtract" when Binary(method) => RuntimeIntrinsic.SimdSubtract,
            "Multiply" when Binary(method) || ByScalar(method) || ScalarBy(method) => RuntimeIntrinsic.SimdMultiply,
            "MultiplyAddEstimate" when Ternary(method) => RuntimeIntrinsic.SimdMultiplyAddEstimate,
            "Divide" when Binary(method) || ByScalar(method) => RuntimeIntrinsic.SimdDivide,
            "Sum" when method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is [var vector] && IsVector(vector) &&
                method.Signature.ReturnSignatureType.Shape == CliTypeShape.GenericMethodParameter =>
                RuntimeIntrinsic.SimdSum,
            "Sqrt" or "SquareRoot" when Unary(method) => RuntimeIntrinsic.SimdSquareRoot,
            "Floor" when Unary(method) => RuntimeIntrinsic.SimdFloor,
            "Ceiling" when Unary(method) => RuntimeIntrinsic.SimdCeiling,
            "Truncate" when Unary(method) => RuntimeIntrinsic.SimdTruncate,
            "Round" when Unary(method) => RuntimeIntrinsic.SimdRound,
            "WidenLower" when Unary(method) => RuntimeIntrinsic.SimdWidenLower,
            "WidenUpper" when Unary(method) => RuntimeIntrinsic.SimdWidenUpper,
            "Narrow" when Binary(method) => RuntimeIntrinsic.SimdNarrow,
            "NarrowWithSaturation" when method.GenericArity == 0 && Binary(method) => NarrowWithSaturation(method),
            "AddSaturate" when Binary(method) => RuntimeIntrinsic.SimdAddSaturate,
            "SubtractSaturate" when Binary(method) => RuntimeIntrinsic.SimdSubtractSaturate,
            "Reverse" when Unary(method) => RuntimeIntrinsic.SimdReverse,
            "ConvertToDouble" or "ConvertToSingle" or "ConvertToInt32" or "ConvertToInt32Native" or
                "ConvertToInt64" or "ConvertToInt64Native" or "ConvertToUInt32" or "ConvertToUInt32Native" or
                "ConvertToUInt64" or "ConvertToUInt64Native" when Unary(method) =>
                RuntimeIntrinsic.SimdConvert,
            "BitwiseAnd" when Binary(method) => RuntimeIntrinsic.SimdBitwiseAnd,
            "BitwiseOr" when Binary(method) => RuntimeIntrinsic.SimdBitwiseOr,
            "Xor" when Binary(method) => RuntimeIntrinsic.SimdExclusiveOr,
            "AndNot" when Binary(method) => RuntimeIntrinsic.SimdAndNot,
            "OnesComplement" when Unary(method) => RuntimeIntrinsic.SimdOnesComplement,
            "Negate" when Unary(method) => RuntimeIntrinsic.SimdNegate,
            "Abs" when Unary(method) => RuntimeIntrinsic.SimdAbsolute,
            "Min" when Binary(method) => RuntimeIntrinsic.SimdMinimum,
            "Max" when Binary(method) => RuntimeIntrinsic.SimdMaximum,
            "MinNative" when Binary(method) => RuntimeIntrinsic.SimdMinimumNative,
            "MaxNative" when Binary(method) => RuntimeIntrinsic.SimdMaximumNative,
            "Equals" when Binary(method) => RuntimeIntrinsic.SimdEquals,
            "GreaterThan" when Binary(method) => RuntimeIntrinsic.SimdGreaterThan,
            "GreaterThanOrEqual" when Binary(method) => RuntimeIntrinsic.SimdGreaterThanOrEqual,
            "LessThan" when Binary(method) => RuntimeIntrinsic.SimdLessThan,
            "LessThanOrEqual" when Binary(method) => RuntimeIntrinsic.SimdLessThanOrEqual,
            "ConditionalSelect" when IsVector(method.Signature.ReturnSignatureType) &&
                method.Signature.ParameterSignatureTypes is [var condition, var left, var right] &&
                IsVector(condition) && IsVector(left) && IsVector(right) =>
                RuntimeIntrinsic.SimdConditionalSelect,
            // Shuffle(Vector128<float>, Vector128<int>) and the rest take indices of
            // the vector's lane width; ShuffleNative may read anything for an index
            // past the last lane: zero, as Shuffle does, unless relaxed SIMD is on.
            "Shuffle" or "ShuffleNative" when IsVector(method.Signature.ReturnSignatureType) &&
                method.Signature.ParameterSignatureTypes is [var vector, var indices] &&
                IsVector(vector) && IsVector(indices) =>
                RuntimeIntrinsic.SimdShuffle,
            "EqualsAll" when Predicate(method) => RuntimeIntrinsic.SimdEqualsAll,
            "LessThanAll" or "LessThanOrEqualAll" or "GreaterThanAll" or "GreaterThanOrEqualAll" when Predicate(method) =>
                RuntimeIntrinsic.SimdCompareAll,
            "LessThanAny" or "LessThanOrEqualAny" or "GreaterThanAny" or "GreaterThanOrEqualAny" when Predicate(method) =>
                RuntimeIntrinsic.SimdCompareAny,
            "EqualsAny" when Predicate(method) => RuntimeIntrinsic.SimdEqualsAny,
            "ExtractMostSignificantBits" when
                method.Signature.ParameterSignatureTypes is [var vector] && IsVector(vector) &&
                method.Signature.ReturnSignatureType.CanonicalName == "primitive:u4" =>
                RuntimeIntrinsic.SimdExtractMostSignificantBits,
            // Create<T>(Vector64<T>, Vector64<T>) and its overload for each element type.
            "Create" when IsVector(method.Signature.ReturnSignatureType) &&
                method.Signature.ParameterSignatureTypes is [var lower, var upper] && IsHalf(lower) && IsHalf(upper) =>
                RuntimeIntrinsic.SimdCreateFromHalves,
            "GetLower" or "GetUpper" when method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is [var vector] && IsVector(vector) &&
                IsHalf(method.Signature.ReturnSignatureType) =>
                RuntimeIntrinsic.SimdGetHalf,
            "WithLower" or "WithUpper" when method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is [var vector, var half] && IsVector(vector) && IsHalf(half) &&
                IsVector(method.Signature.ReturnSignatureType) =>
                RuntimeIntrinsic.SimdWithHalf,
            "Create" when method.GenericArity == 1 &&
                IsVector(method.Signature.ReturnSignatureType) &&
                method.Signature.ParameterSignatureTypes is [{ Shape: CliTypeShape.GenericMethodParameter }] =>
                RuntimeIntrinsic.SimdCreateBroadcast,
            "Create" when method.GenericArity == 0 => CreateFromElements(method),
            "CreateScalar" or "CreateScalarUnsafe" when Scalar(method) => RuntimeIntrinsic.SimdCreateScalar,
            // The lanes of the two operands in a fixed order, one byte shuffle for
            // each lane width.
            "ZipLower" or "ZipUpper" or "UnzipEven" or "UnzipOdd" or "ConcatLowerLower" or
                "ConcatLowerUpper" or "ConcatUpperLower" or "ConcatUpperUpper" when Binary(method) =>
                RuntimeIntrinsic.SimdPermute,
            "LoadUnsafe" when Load(method, CliTypeShape.ManagedByReference) => RuntimeIntrinsic.SimdLoad,
            "Load" when Load(method, CliTypeShape.UnmanagedPointer) => RuntimeIntrinsic.SimdLoad,
            "StoreUnsafe" when Store(method, CliTypeShape.ManagedByReference) => RuntimeIntrinsic.SimdStore,
            "Store" when Store(method, CliTypeShape.UnmanagedPointer) => RuntimeIntrinsic.SimdStore,
            "GetElement" when method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is [var vector, { CanonicalName: "primitive:i4" }] &&
                IsVector(vector) &&
                method.Signature.ReturnSignatureType.Shape == CliTypeShape.GenericMethodParameter =>
                RuntimeIntrinsic.SimdGetElement,
            "WithElement" when method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is
                    [var vector, { CanonicalName: "primitive:i4" }, { Shape: CliTypeShape.GenericMethodParameter }] &&
                IsVector(vector) && IsVector(method.Signature.ReturnSignatureType) =>
                RuntimeIntrinsic.SimdWithElement,
            // The same 16 bytes viewed with another element type. The names are
            // listed: Asin, and whatever upstream adds, keeps its managed body.
            "As" or "AsByte" or "AsSByte" or "AsInt16" or "AsUInt16" or "AsInt32" or "AsUInt32" or
                "AsInt64" or "AsUInt64" or "AsNInt" or "AsNUInt" or "AsSingle" or "AsDouble" or
                "AsVector" or "AsVector128" or "AsVectorByte" or "AsVectorSByte" or "AsVectorInt16" or
                "AsVectorUInt16" or "AsVectorInt32" or "AsVectorUInt32" or "AsVectorInt64" or
                "AsVectorUInt64" or "AsVectorNInt" or "AsVectorNUInt" or "AsVectorSingle" or
                "AsVectorDouble" when Unary(method) =>
                RuntimeIntrinsic.SimdReinterpret,
            "ToScalar" when method.GenericArity == 1 &&
                method.Signature.ParameterSignatureTypes is [var vector] && IsVector(vector) &&
                method.Signature.ReturnSignatureType.Shape == CliTypeShape.GenericMethodParameter =>
                RuntimeIntrinsic.SimdToScalar,
            _ => null,
        };
    }

    // A double past the largest float converts to infinity, saturating or not.
    private static RuntimeIntrinsic NarrowWithSaturation(MethodDefinitionModel method) =>
        method.Signature.ParameterSignatureTypes[0].TypeArguments is [{ CanonicalName: "primitive:f8" }]
            ? RuntimeIntrinsic.SimdNarrow
            : RuntimeIntrinsic.SimdNarrowSaturate;

    // Vector128's views of System.Numerics' float vectors, upstream's
    // [Intrinsic] AsVector128, AsVector128Unsafe, AsVector2, AsVector3,
    // AsVector4, AsQuaternion and AsPlane.
    private static RuntimeIntrinsic? NumericsBridge(MethodDefinitionModel method)
    {
        if (method.GenericArity != 0 || method.Signature.ParameterSignatureTypes is not [var source])
        {
            return null;
        }
        var result = method.Signature.ReturnSignatureType;
        return method.Name switch
        {
            "AsVector128" or "AsVector128Unsafe" when IsNumericsVector(source) && IsVector(result) =>
                RuntimeIntrinsic.NumericsToVector128,
            "AsVector2" or "AsVector3" or "AsVector4" or "AsQuaternion" or "AsPlane"
                when IsVector(source) && IsNumericsVector(result) =>
                RuntimeIntrinsic.NumericsFromVector128,
            _ => null,
        };
    }

    private static bool IsNumericsVector(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.Named && type.CoreLibFullName is
            "System.Numerics.Vector2" or "System.Numerics.Vector3" or "System.Numerics.Vector4" or
            "System.Numerics.Quaternion" or "System.Numerics.Plane";

    // The non-generic overloads: one element broadcasts, one per lane fills the
    // lanes in order.
    private static RuntimeIntrinsic? CreateFromElements(MethodDefinitionModel method)
    {
        var result = method.Signature.ReturnSignatureType;
        if (!IsVector(result) || result.TypeArguments is not [var element] ||
            method.Signature.ParameterSignatureTypes.IsEmpty ||
            !method.Signature.ParameterSignatureTypes.All(parameter => parameter.Equals(element)))
        {
            return null;
        }

        int? lanes = element.CanonicalName switch
        {
            "primitive:i1" or "primitive:u1" => 16,
            "primitive:i2" or "primitive:u2" => 8,
            "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
            "primitive:i8" or "primitive:u8" or "primitive:f8" => 2,
            "primitive:nativeint" or "primitive:nativeuint" => null,
            _ => 0,
        };
        var count = method.Signature.ParameterSignatureTypes.Length;
        return count == 1 && lanes != 0 ? RuntimeIntrinsic.SimdCreateBroadcast
            : count == lanes ? RuntimeIntrinsic.SimdCreateElements
            : null;
    }

    // Load(T*), LoadUnsafe(ref readonly T) and LoadUnsafe(ref readonly T, nuint).
    private static bool Load(MethodDefinitionModel method, CliTypeShape address) =>
        method.GenericArity == 1 &&
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes switch
        {
            [var source] => source.Shape == address,
            [var source, var offset] => address == CliTypeShape.ManagedByReference &&
                source.Shape == address && offset.CanonicalName == "primitive:nativeuint",
            _ => false,
        };

    // Store(T*) and StoreUnsafe(ref T) with an optional nuint element offset.
    private static bool Store(MethodDefinitionModel method, CliTypeShape address) =>
        method.GenericArity == 1 &&
        method.Signature.ReturnType == CliValueKind.Void &&
        method.Signature.ParameterSignatureTypes switch
        {
            [var source, var destination] => IsVector(source) && destination.Shape == address,
            [var source, var destination, var offset] => address == CliTypeShape.ManagedByReference &&
                IsVector(source) && destination.Shape == address &&
                offset.CanonicalName == "primitive:nativeuint",
            _ => false,
        };

    private static bool Unary(MethodDefinitionModel method) =>
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes is [var value] && IsVector(value);

    private static bool Binary(MethodDefinitionModel method) =>
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes is [var left, var right] &&
        IsVector(left) && IsVector(right);

    // CreateScalar<T>(T) and the overloads that take one element type. Every
    // CreateScalar of Vector128 and Vector returns its vector.
    private static bool Scalar(MethodDefinitionModel method) =>
        method.Signature.ParameterSignatureTypes is [var value] &&
        (method.GenericArity == 1 && value.Shape == CliTypeShape.GenericMethodParameter ||
         method.GenericArity == 0 && method.Signature.ReturnSignatureType.TypeArguments is [var element] &&
         value.Equals(element));

    private static bool Ternary(MethodDefinitionModel method) =>
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes is [var left, var right, var addend] &&
        IsVector(left) && IsVector(right) && IsVector(addend);

    // A vector divided by a scalar of its element type.
    private static bool ByScalar(MethodDefinitionModel method) =>
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes is [var left, var right] &&
        IsVector(left) && !IsVector(right);

    // A scalar of the element type times a vector.
    private static bool ScalarBy(MethodDefinitionModel method) =>
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes is [var left, var right] &&
        !IsVector(left) && IsVector(right);

    private static bool Predicate(MethodDefinitionModel method) =>
        method.Signature.ReturnSignatureType.CanonicalName == "primitive:bool" &&
        method.Signature.ParameterSignatureTypes is [var left, var right] &&
        IsVector(left) && IsVector(right);

    private static bool Shift(MethodDefinitionModel method) =>
        IsVector(method.Signature.ReturnSignatureType) &&
        method.Signature.ParameterSignatureTypes is [var value, var count] &&
        IsVector(value) && count.CanonicalName == "primitive:i4";

    internal static bool IsVector(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation &&
        type.ElementType!.CoreLibFullName is Vector128OfT or VectorOfT;

    // A Vector64<T>, half of a Vector128<T>.
    private static bool IsHalf(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation && type.ElementType!.CoreLibFullName is Vector64OfT;
}
