// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

public sealed class JavaScriptImportSignatureValidator : IJavaScriptImportSignatureValidator
{
    private readonly IJavaScriptAsyncResultValidator _asyncResults;
    private readonly IJavaScriptMarshalAsValidator _marshalAs;
    private readonly IJavaScriptImportCallbackValidator _callbacks;

    public JavaScriptImportSignatureValidator(
        IJavaScriptAsyncResultValidator asyncResults,
        IJavaScriptMarshalAsValidator marshalAs,
        IJavaScriptImportCallbackValidator callbacks)
    {
        _asyncResults = asyncResults ?? throw new ArgumentNullException(nameof(asyncResults));
        _marshalAs = marshalAs ?? throw new ArgumentNullException(nameof(marshalAs));
        _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    }

    public string? Validate(MethodSignatureModel signature, JavaScriptMarshalAs marshalAs, bool isPromise,
        Func<CliTypeIdentity, MethodSignatureModel?> invoke)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(marshalAs);
        ArgumentNullException.ThrowIfNull(invoke);
        var asyncReturn = JavaScriptAsyncSignature.Classify(signature.ReturnSignatureType);
        if (!asyncReturn.IsAsync && signature.ReturnType != CliValueKind.Void && !JavaScriptBoundaryShapes.IsHostValue(signature.ReturnSignatureType) ||
            signature.ParameterSignatureTypes.Any(type =>
                !JavaScriptBoundaryShapes.IsJavaScriptScalar(type) && !JavaScriptBoundaryShapes.IsString(type) &&
                !JavaScriptBoundaryShapes.IsValueArray(type) && !JavaScriptBoundaryShapes.IsMemoryView(type) &&
                !JavaScriptBoundaryShapes.IsHostObject(type) && !JavaScriptConversion.IsHandleValue(type) && invoke(type) is null))
        {
            return "JSImport currently supports primitive scalars, DateTime, DateTimeOffset, their nullables, string, object, Exception, primitive number arrays such as byte[] or double[], string[], JSObject[], object[], Span<T>, ReadOnlySpan<T> or ArraySegment<T> of a primitive number, JSObject, and supported delegate parameters and the same values except spans and ArraySegment<T>, JSSubscription, or void results";
        }
        if (_marshalAs.Validate(signature, marshalAs, invoke) is { } marker) return marker;
        // A span reaches JavaScript as a view that is valid only until the call returns.
        if ((asyncReturn.IsAsync || isPromise) && signature.ParameterSignatureTypes.Any(JavaScriptBoundaryShapes.IsMemoryView))
        {
            return "JSImport Span<T> and ReadOnlySpan<T> parameters are views valid only during the call, so an asynchronous JSImport cannot take them; pass a number array instead";
        }
        if (asyncReturn.IsAsync)
        {
            if (isPromise)
            {
                return "JSImportPromise is the callback-compatible lowered form; use ordinary [JSImport] for Task or ValueTask results";
            }
            if (_asyncResults.Validate(asyncReturn, "JSImport") is { } result) return result;
        }
        return _callbacks.Validate(signature, isPromise, invoke);
    }
}
