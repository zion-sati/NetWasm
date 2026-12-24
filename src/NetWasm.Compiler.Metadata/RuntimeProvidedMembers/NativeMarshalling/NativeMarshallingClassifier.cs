// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Chooses how a marshalling stub passes each parameter and result. NetWasm marshals what desktop .NET passes without
// converting it: SafeHandle and CriticalHandle values, results and by-reference parameters, HandleRef values and arrays
// of blittable elements, which it pins; and it converts bool and char values, by value, by reference and as results,
// strings, StringBuilder arguments, arrays of bool, char, string and converting struct elements, and structs holding a
// bool or char through their native copy, as desktop .NET does on Unix (NativeScalarMarshalling, NativeStringMarshalling,
// NativeStringBuilderMarshalling, NativeArrayMarshalling, NativeStructLayoutPlanner). Anything else desktop .NET's
// runtime marshalling converts (generic delegates, classes with layout, custom marshalers, arrays by reference) is outside
// NetWasm's native profile and fails the build where a program reaches it.
internal sealed class NativeMarshallingClassifier(
    ImmutableArray<INativeArgumentPlanner> arguments,
    ImmutableArray<INativeResultPlanner> results) : INativeMarshallingClassifier
{
    // The native signature tells the struct positions apart: one the stub's declaration lowered to its native copy
    // (NativeMarshallingStubSignature) passes as that copy, and a native function with a parameter more than the stub
    // returns its struct result through it.
    public NativeStubStreams Classify(MethodInstanceModel stub, NativeImportDeclaration import, MethodSignatureModel native)
    {
        ArgumentNullException.ThrowIfNull(stub);
        ArgumentNullException.ThrowIfNull(import);
        ArgumentNullException.ThrowIfNull(native);
        if (stub.Definition.DisablesRuntimeMarshalling) return NativeStubStreams.Unconverted(stub.Signature);
        var parameters = stub.Signature.ParameterSignatureTypes;
        // A variadic call's native method takes its fixed parameters and then the buffer for the rest, and none of its
        // positions is a struct's native copy (NativeMarshallingStubSignature), so each keeps its own type.
        var variadic = stub.Definition.NativeMarshallingStub?.Variadic is not null;
        var leading = variadic ? 0 : native.ParameterSignatureTypes.Length - parameters.Length;
        return new(
            [.. parameters.Select((type, index) => Argument(new(index, type.Unmodified(),
                variadic ? type.Unmodified() : native.ParameterSignatureTypes[leading + index], import.MarshalAs[index],
                import.MarshalAs.ArrayElement(index), import.Attributes, import.ParameterFlows[index], stub.CanonicalName)))],
            Result(new(stub.Signature.ReturnSignatureType.Unmodified(), native.ReturnSignatureType, leading == 1, import.MarshalAs.Result,
                import.Attributes, stub.CanonicalName)));
    }

    private NativeArgumentStreams Argument(NativeArgumentRequest request)
    {
        foreach (var planner in arguments)
        {
            if (planner.Plan(request) is { } streams) return streams;
        }
        throw new InvalidOperationException($"No planner passes an argument of type '{request.Type.CanonicalName}'.");
    }

    private NativeResultStreams Result(NativeResultRequest request)
    {
        foreach (var planner in results)
        {
            if (planner.Plan(request) is { } streams) return streams;
        }
        throw new InvalidOperationException($"No planner returns a result of type '{request.Type.CanonicalName}'.");
    }
}
