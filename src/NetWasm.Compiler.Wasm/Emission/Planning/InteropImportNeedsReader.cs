// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class InteropImportNeedsReader(IRequestedExportMethodSelector exportMethods) : IInteropImportNeedsReader
{
    private readonly IRequestedExportMethodSelector _exportMethods =
        exportMethods ?? throw new ArgumentNullException(nameof(exportMethods));

    public InteropImportNeeds Read(WasmEmissionRequest request, bool useJavaScriptExportBoundary)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requestedExports = _exportMethods.Select(
            request.RequestedExports,
            request.MethodInstances);
        var hasStrings = request.JSImportMethods.Any(method =>
            InteropTypeClassifier.IsString(ImportResult(method))) ||
            request.HostCallbacks.Any(callback => callback.Invoke.Signature
                .ParameterSignatureTypes.Any(InteropTypeClassifier.IsString)) ||
            useJavaScriptExportBoundary &&
            requestedExports.Values.Any(method =>
                method.Signature.ParameterSignatureTypes.Any(
                    InteropTypeClassifier.IsString) ||
                InteropTypeClassifier.IsString(
                    method.Signature.ReturnSignatureType));
        // A handle value's import result handle is released once CoreLib converts it.
        var hasObjects = request.JSImportMethods.Any(method =>
            InteropTypeClassifier.IsHostObject(ImportResult(method)) ||
            InteropTypeClassifier.IsHandleValue(ImportResult(method)) ||
            method.Signature.ParameterSignatureTypes.Any(InteropTypeClassifier.IsHostObject)) ||
            useJavaScriptExportBoundary &&
            requestedExports.Values.Any(method =>
                method.Signature.ParameterSignatureTypes.Any(InteropTypeClassifier.IsJSObject) ||
                InteropTypeClassifier.IsJSObject(method.Signature.ReturnSignatureType));
        var hasSubscriptions = request.JSImportMethods.Any(method =>
            InteropTypeClassifier.IsSubscription(method.Signature.ReturnSignatureType));
        return new(hasStrings, hasObjects, hasSubscriptions);
    }

    // An async import settles with the Task's result, which marshals like a synchronous one.
    private static CliTypeIdentity ImportResult(MethodDefinitionModel method) =>
        JavaScriptAsyncSignature.Classify(method.Signature.ReturnSignatureType).ResultType
            ?? method.Signature.ReturnSignatureType;
}
