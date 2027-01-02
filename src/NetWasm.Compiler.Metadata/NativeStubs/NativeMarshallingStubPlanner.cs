// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// Which P/Invokes compile to a marshalling stub, and the native signature its stub calls. A position desktop .NET's
// runtime marshalling converts, a class, an array or a HandleRef, by value or by reference, becomes a native-sized
// integer, as its IL stub passes it; a bool or char, by value or by reference, becomes the native scalar it marshals as
// (NativeScalarMarshalling); every other position passes unchanged. A [MarshalAs] its position cannot take also makes a
// stub, whose builder reports it where a program reaches the method, and so does SetLastError, which the stub's body
// keeps around its call. The stub's builder, which knows the types, accepts
// the handles and blittable arrays NetWasm marshals and rejects the rest.
internal sealed class NativeMarshallingStubPlanner : INativeMarshallingStubPlanner
{
    // A signature is planned as wasm32 passes it; wasm64's differs only where a native-sized integer is.
    private const int PointerSize = 4;

    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);

    // With the import, as an assembly that keeps runtime marshalling declares it, its bool and char positions and its
    // [MarshalAs] types take part. With its structs' native layouts, a struct that converts (NativeStructLayout) passes
    // as the Wasm C ABI passes its native copy: by value as its single scalar or as the copy's address, by reference as
    // the copy's address, and as a result as its single scalar or through a leading pointer to the native result,
    // which the function then returns nothing for.
    public MethodSignatureModel? Plan(MethodSignatureModel signature, NativeImportDeclaration? import,
        INativeStructLayoutPlanner? structs)
    {
        ArgumentNullException.ThrowIfNull(signature);
        var attributes = import?.Attributes ?? default;
        var lowered = (attributes & MethodImportAttributes.SetLastError) != 0;
        var parameters = signature.ParameterSignatureTypes
            .Select((type, index) => Struct(type, structs, ref lowered) ?? Lower(type,
                import is null ? null : import.MarshalAs[index], attributes, import is not null, ref lowered))
            .ToImmutableArray();
        var resultType = signature.ReturnSignatureType;
        if (structs is not null && resultType.Unmodified() is var result && NativeMarshallingStubSignature.IsStruct(result) &&
            structs.Plan(result, PointerSize) is { Converts: true } layout)
        {
            lowered = true;
            return layout.Scalar is { } scalar
                ? new MethodSignatureModel(scalar, parameters)
                : new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), parameters.Insert(0, NativeInt));
        }
        var loweredResult = Lower(resultType, import?.MarshalAs.Result, attributes, import is not null, ref lowered);
        return lowered ? new MethodSignatureModel(loweredResult, parameters) : null;
    }

    // A struct parameter that converts: its single scalar, or the address of its native copy.
    private static CliTypeIdentity? Struct(CliTypeIdentity type, INativeStructLayoutPlanner? structs, ref bool lowered)
    {
        if (structs is null) return null;
        var byReference = type.Shape == CliTypeShape.ManagedByReference;
        var value = (byReference ? type.ElementType! : type).Unmodified();
        if (!NativeMarshallingStubSignature.IsStruct(value) || structs.Plan(value, PointerSize) is not { Converts: true } layout)
            return null;
        lowered = true;
        return !byReference && layout.Scalar is { } scalar ? scalar : NativeInt;
    }

    private static CliTypeIdentity Lower(CliTypeIdentity type, UnmanagedType? marshalAs, MethodImportAttributes attributes,
        bool scalars, ref bool lowered)
    {
        if (Converts(type))
        {
            lowered = true;
            return NativeInt;
        }
        if (type.Shape == CliTypeShape.ManagedByReference && Converts(type.ElementType!))
        {
            lowered = true;
            return CliTypeIdentity.ManagedByReference(NativeInt);
        }
        if (!scalars)
        {
            return type;
        }
        var byReference = type.Shape == CliTypeShape.ManagedByReference;
        var value = (byReference ? type.ElementType! : type).Unmodified();
        if (NativeScalarMarshalling.Converts(value))
        {
            lowered = true;
            // A [MarshalAs] the position cannot take keeps its type; the stub's builder reports it.
            return NativeScalarMarshalling.Form(value, marshalAs, attributes) is { } form
                ? byReference ? CliTypeIdentity.ManagedByReference(form.Native) : form.Native
                : type;
        }
        if (value.Shape == CliTypeShape.Primitive && NativeScalarMarshalling.Mismatch(value, marshalAs) is not null)
        {
            lowered = true;
        }
        return type;
    }

    private static bool Converts(CliTypeIdentity type)
    {
        type = type.Unmodified();
        return type.Shape switch
        {
            CliTypeShape.SzArray or CliTypeShape.Array => true,
            CliTypeShape.Named or CliTypeShape.GenericInstantiation or CliTypeShape.Primitive =>
                type.StackKind == CliValueKind.ManagedReference || type.FullName == NativeMarshallingStubSignature.HandleRef,
            _ => false,
        };
    }
}
