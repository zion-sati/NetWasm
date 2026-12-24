// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

public sealed class JavaScriptImportCallbackValidator : IJavaScriptImportCallbackValidator
{
    public string? Validate(MethodSignatureModel signature, bool isPromise, Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(invoke);
        var callbacks = signature.ParameterSignatureTypes.Select(type => invoke(type)).OfType<MethodSignatureModel>().ToArray();
        if (isPromise)
        {
            if (callbacks.Length != 2 || !JavaScriptBoundaryShapes.IsJSSubscription(signature.ReturnSignatureType) ||
                !signature.ParameterSignatureTypes.TakeLast(2).All(type => invoke(type) is not null))
            {
                return "JSImportPromise requires success and failure delegate parameters at the end of the signature and a JSSubscription result";
            }
            if (callbacks[0].ReturnType != CliValueKind.Void || callbacks[0].ParameterSignatureTypes.Length != 1 ||
                callbacks[1].ReturnType != CliValueKind.Void || !callbacks[1].ParameterSignatureTypes.IsEmpty)
            {
                return "JSImportPromise requires Action<T> success and Action failure callbacks";
            }
        }
        if (callbacks.Length == 0) return null;
        // A JSSubscription result releases the one callback it owns when disposed. With any other result the
        // callbacks belong to JavaScript, which keeps each until it drops the function, as on .NET.
        if (!isPromise && callbacks.Length != 1 && JavaScriptBoundaryShapes.IsJSSubscription(signature.ReturnSignatureType))
        {
            return "a JSImport returning JSSubscription takes exactly one delegate parameter, which disposing the subscription releases";
        }
        // A callback is entered as a synchronous export is, with the same values.
        return callbacks.Any(callback =>
                callback.ReturnType != CliValueKind.Void && !JavaScriptBoundaryShapes.IsJavaScriptScalar(callback.ReturnSignatureType) &&
                !JavaScriptBoundaryShapes.IsExportReference(callback.ReturnSignatureType) ||
                callback.ParameterSignatureTypes.Any(type =>
                    !JavaScriptBoundaryShapes.IsJavaScriptScalar(type) && !JavaScriptBoundaryShapes.IsExportReference(type)))
            ? "JSImport callbacks support primitive scalar, DateTime, DateTimeOffset, nullable, string, object, Exception, primitive number array, string[], JSObject[], object[], or JSObject parameters and the same results or void, as a synchronous JSExport does"
            : null;
    }
}
