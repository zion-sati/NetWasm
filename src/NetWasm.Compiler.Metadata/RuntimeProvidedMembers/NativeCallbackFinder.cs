// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// A callback converts any value but a handle, a string and a delegate, by value and by reference, and takes arrays of
// values and strings by value (NativeCallbackClassifier).
internal sealed class NativeCallbackFinder : INativeCallbackFinder
{
    private readonly INativeDelegateTypeFinder _delegates;
    private readonly IMethodRepository _methods;

    public NativeCallbackFinder(INativeDelegateTypeFinder delegates, IMethodRepository methods)
    {
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    }

    public MethodDefinitionModel? Find(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _delegates.Find(type) is { NativeDelegateCallback: { } callback } invoke &&
            invoke.Signature.ParameterSignatureTypes.All(type => Converts(type) || IsArray(type)) &&
            Converts(invoke.Signature.ReturnSignatureType)
            ? _methods.GetMethod(callback)
            : null;
    }

    private bool Converts(CliTypeIdentity type)
    {
        type = type.Unmodified();
        var byReference = type.Shape == CliTypeShape.ManagedByReference;
        var value = (byReference ? type.ElementType! : type).Unmodified();
        return value.StackKind != CliValueKind.ManagedReference
            ? value.FullName != NativeMarshallingStubSignature.HandleRef
            : _delegates.Find(value) is not null || NativeStringMarshalling.IsString(value);
    }

    // An array of values or strings. No class of CoreLib converts an array of pointers, which cannot be a type argument.
    private static bool IsArray(CliTypeIdentity type) =>
        type.Unmodified() is { Shape: CliTypeShape.SzArray } array && array.ElementType!.Unmodified() is var element &&
        (NativeStringMarshalling.IsString(element) || element.StackKind != CliValueKind.ManagedReference &&
            element.Shape is not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer));
}
