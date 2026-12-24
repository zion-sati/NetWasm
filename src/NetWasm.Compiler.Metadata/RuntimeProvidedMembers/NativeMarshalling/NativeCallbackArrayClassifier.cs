// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Chooses how an array native code passes to a callback becomes a managed one, and how many elements it has: SizeConst
// plus the parameter SizeParamIndex names. A blittable array is a copy too, since the memory is native code's.
internal sealed class NativeCallbackArrayClassifier : INativeCallbackArrayClassifier
{
    private readonly NativeMarshallingMembers _members;
    private readonly INativeBlittableTypeClassifier _blittable;
    private readonly INativeArrayMethodResolver _arrays;
    private readonly INativeStructCopierFactory _copiers;

    public NativeCallbackArrayClassifier(NativeMarshallingMembers members, INativeBlittableTypeClassifier blittable,
        INativeArrayMethodResolver arrays, INativeStructCopierFactory copiers)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _blittable = blittable ?? throw new ArgumentNullException(nameof(blittable));
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _copiers = copiers ?? throw new ArgumentNullException(nameof(copiers));
    }

    public NativeArgumentStreams Classify(int parameter, int leading, MethodSignatureModel invoke, NativeImportDeclaration declaration,
        string method)
    {
        ArgumentNullException.ThrowIfNull(invoke);
        ArgumentNullException.ThrowIfNull(declaration);
        if (declaration.MarshalAs[parameter] is not (null or UnmanagedType.LPArray))
        {
            throw Unsupported(method, NativeArrayMarshalling.ArrayMismatch);
        }
        var element = invoke.ParameterSignatureTypes[parameter].Unmodified().ElementType!.Unmodified();
        var flow = declaration.ParameterFlows[parameter];
        var isIn = flow == NativeParameterFlow.None || (flow & NativeParameterFlow.In) != 0;
        var isOut = (flow & NativeParameterFlow.Out) != 0;
        var length = Length(declaration.MarshalAs.ArraySize(parameter), leading, invoke, method);
        var argument = leading + parameter;
        if (Form(element, declaration.MarshalAs.ArrayElement(parameter), declaration.Attributes, method) is { } form)
        {
            return NativeCallbackArrayArguments.Plan(argument, element, length, _arrays.Resolve(element, form), isIn, isOut);
        }
        return NativeMarshallingStubSignature.IsStruct(element) &&
            _copiers.Create(element, NativeScalarConversions.For(_members, declaration.Attributes)) is { } copier
            ? NativeCallbackArrayArguments.PlanStructs(argument, element, length, copier, isIn, isOut)
            : throw Unsupported(method, "The elements of an array native code passes to a delegate must be blittable, bool, char, " +
                "strings, or structs of such fields, without fixed arrays by [MarshalAs] or auto layout.");
    }

    private NativeArrayElementForm? Form(CliTypeIdentity element, UnmanagedType? subtype,
        System.Reflection.MethodImportAttributes attributes, string method)
    {
        if (NativeArrayMarshalling.IsUtf16Char(element, subtype, attributes) || _blittable.IsBlittable(element))
        {
            return NativeArrayElementForm.Blittable;
        }
        return !NativeArrayMarshalling.Converts(element)
            ? null
            : NativeArrayMarshalling.Form(element, subtype, attributes) ??
                throw Unsupported(method, NativeArrayMarshalling.Mismatch(element));
    }

    private static ImmutableArray<CilBodyElement> Length(NativeArraySize size, int leading, MethodSignatureModel invoke, string method)
    {
        var constant = Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(size.Constant));
        if (size.Parameter is not { } parameter) return [constant];
        if (parameter >= invoke.ParameterSignatureTypes.Length)
        {
            throw Unsupported(method, "An array's SizeParamIndex must name one of the delegate's parameters.");
        }
        var type = invoke.ParameterSignatureTypes[parameter].Unmodified();
        var byReference = type.Shape == CliTypeShape.ManagedByReference;
        var value = (byReference ? type.ElementType! : type).Unmodified();
        var unsigned = value.CanonicalName is "primitive:u1" or "primitive:u2" or "primitive:u4" or "primitive:u8" or "primitive:nativeuint";
        if (!unsigned && value.CanonicalName is not ("primitive:i1" or "primitive:i2" or "primitive:i4" or "primitive:i8" or "primitive:nativeint"))
        {
            throw Unsupported(method, "The parameter an array's SizeParamIndex names must be an integer, by value or by reference.");
        }
        return
        [
            Argument(leading + parameter),
            .. byReference ? [Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(value))] : ImmutableArray<CilBodyElement>.Empty,
            Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, DestinationUnsigned: false, Checked: true,
                SourceUnsigned: unsigned, Native: false)),
            .. size.Constant == 0 ? [] : (ImmutableArray<CilBodyElement>)[constant, Op(CilOperation.AddChecked)],
        ];
    }

    private static CompilerException Unsupported(string method, string message) =>
        new(new(DiagnosticCode.NativeInterop, message, method));
}
