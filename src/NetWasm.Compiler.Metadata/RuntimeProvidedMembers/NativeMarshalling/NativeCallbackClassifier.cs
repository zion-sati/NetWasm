// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Chooses how a delegate type's native callback converts what native code passes: the conversions of
// NativeMarshallingClassifier the other way round, for the signatures NativeCallbackFinder takes.
internal sealed class NativeCallbackClassifier : INativeCallbackClassifier
{
    private readonly NativeMarshallingMembers _members;
    private readonly INativeStructCopierFactory _copiers;
    private readonly INativeDelegateTypeFinder _delegates;
    private readonly INativeCallbackArrayClassifier _arrays;

    public NativeCallbackClassifier(NativeMarshallingMembers members, INativeStructCopierFactory copiers,
        INativeDelegateTypeFinder delegates, INativeCallbackArrayClassifier arrays)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
        _copiers = copiers ?? throw new ArgumentNullException(nameof(copiers));
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
    }

    public NativeStubStreams Classify(MethodInstanceModel callback, MethodSignatureModel invoke, NativeFunctionPointerCall native)
    {
        ArgumentNullException.ThrowIfNull(callback);
        ArgumentNullException.ThrowIfNull(invoke);
        ArgumentNullException.ThrowIfNull(native);
        if (callback.Definition.DisablesRuntimeMarshalling) return NativeStubStreams.Unconverted(invoke);
        var method = callback.DeclaringType.CanonicalName;
        var parameters = invoke.ParameterSignatureTypes;
        // A struct result that converts goes to native memory whose address comes before the arguments.
        var leading = native.Native.ParameterSignatureTypes.Length - parameters.Length;
        return new(
            [.. parameters.Select((type, index) =>
                type.Unmodified().Shape == CliTypeShape.SzArray
                    ? _arrays.Classify(index, leading, invoke, native.Declaration, method)
                    : Argument(leading + index, index, type.Unmodified(), native.Native.ParameterSignatureTypes[leading + index],
                    native.Declaration, method))],
            Result(invoke.ReturnSignatureType.Unmodified(), leading == 1 ? null : native.Native.ReturnSignatureType,
                native.Declaration, method));
    }

    private NativeArgumentStreams Argument(int argument, int parameter, CliTypeIdentity type, CliTypeIdentity native,
        NativeImportDeclaration declaration, string method)
    {
        var flow = declaration.ParameterFlows[parameter];
        var goesIn = flow == NativeParameterFlow.None || (flow & NativeParameterFlow.In) != 0;
        var comesOut = flow == NativeParameterFlow.None || (flow & NativeParameterFlow.Out) != 0;
        var byReference = type.Shape == CliTypeShape.ManagedByReference;
        var value = (byReference ? type.ElementType! : type).Unmodified();
        if (NativeScalarMarshalling.Converts(value))
        {
            var form = Scalar(value, declaration.MarshalAs[parameter], declaration.Attributes, method);
            var conversions = Conversions(declaration.Attributes);
            return byReference
                ? NativeCallbackArguments.ScalarByReference(argument, value, form, goesIn, comesOut, conversions)
                : NativeCallbackArguments.Scalar(argument, form, conversions);
        }
        if (NativeStringMarshalling.IsString(value))
        {
            var text = Text(declaration.MarshalAs[parameter], declaration.Attributes, method);
            return byReference
                ? NativeCallbackArguments.StringByReference(argument, text, goesIn, comesOut, _members)
                : NativeCallbackArguments.String(argument, text, _members);
        }
        if (_delegates.Find(value) is not null)
        {
            return byReference
                ? NativeCallbackArguments.DelegateByReference(argument, value, goesIn, comesOut, _members)
                : NativeCallbackArguments.Delegate(argument, value, _members);
        }
        if (NativeMarshallingStubSignature.IsStruct(value) && !native.Equals(type))
        {
            return NativeCallbackArguments.Struct(argument, value, Copier(value, declaration.Attributes, method), native, byReference,
                goesIn, comesOut);
        }
        return PassThroughArgumentMarshaller.Plan(argument);
    }

    private NativeResultStreams Result(CliTypeIdentity type, CliTypeIdentity? native, NativeImportDeclaration declaration, string method)
    {
        if (NativeScalarMarshalling.Converts(type))
        {
            return NativeCallbackResults.Scalar(
                Scalar(type, declaration.MarshalAs.Result, declaration.Attributes, method), Conversions(declaration.Attributes));
        }
        if (NativeStringMarshalling.IsString(type))
        {
            return NativeCallbackResults.String(Text(declaration.MarshalAs.Result, declaration.Attributes, method), _members);
        }
        if (_delegates.Find(type) is not null)
        {
            return NativeCallbackResults.Delegate(type, _members);
        }
        return NativeMarshallingStubSignature.IsStruct(type) && !type.Equals(native)
            ? NativeCallbackResults.Struct(type, Copier(type, declaration.Attributes, method), native)
            : ValueResultMarshaller.Plan(type);
    }

    private static NativeScalarForm Scalar(CliTypeIdentity type, UnmanagedType? marshalAs, MethodImportAttributes attributes, string method) =>
        NativeScalarMarshalling.Form(type, marshalAs, attributes) ??
        throw Unsupported(method, NativeScalarMarshalling.Mismatch(type, marshalAs)!);

    private static NativeStringForm Text(UnmanagedType? marshalAs, MethodImportAttributes attributes, string method) =>
        NativeStringMarshalling.Form(marshalAs, attributes) ?? throw Unsupported(method, NativeStringMarshalling.Mismatch);

    // The type has a native copy: its declaration's native signature was planned with one (NativeMarshallingStubPlanner).
    private INativeStructCopier Copier(CliTypeIdentity type, MethodImportAttributes attributes, string method) =>
        _copiers.Create(type, Conversions(attributes)) ??
        throw new CompilerException(new(DiagnosticCode.CompilerInvariant, "A planned native copy of a struct has no copier.", method));

    private NativeScalarConversions Conversions(MethodImportAttributes attributes) => NativeScalarConversions.For(_members, attributes);

    private static CompilerException Unsupported(string method, string message) =>
        new(new(DiagnosticCode.NativeInterop, message, method));
}
