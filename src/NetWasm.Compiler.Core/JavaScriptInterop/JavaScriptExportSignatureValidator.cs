// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// An export takes no delegate.
public sealed class JavaScriptExportSignatureValidator : IJavaScriptExportSignatureValidator
{
    private readonly IJavaScriptAsyncResultValidator _asyncResults;
    private readonly IJavaScriptMarshalAsValidator _marshalAs;

    public JavaScriptExportSignatureValidator(
        IJavaScriptAsyncResultValidator asyncResults,
        IJavaScriptMarshalAsValidator marshalAs)
    {
        _asyncResults = asyncResults ?? throw new ArgumentNullException(nameof(asyncResults));
        _marshalAs = marshalAs ?? throw new ArgumentNullException(nameof(marshalAs));
    }

    public string? Validate(MethodSignatureModel signature, JavaScriptMarshalAs marshalAs)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(marshalAs);
        var asyncReturn = JavaScriptAsyncSignature.Classify(signature.ReturnSignatureType);
        if (!asyncReturn.IsAsync)
        {
            if (signature.ParameterSignatureTypes.Any(type => !JavaScriptBoundaryShapes.IsJavaScriptScalar(type) && !JavaScriptBoundaryShapes.IsExportReference(type)) ||
                signature.ReturnType != CliValueKind.Void && !JavaScriptBoundaryShapes.IsJavaScriptScalar(signature.ReturnSignatureType) &&
                !JavaScriptBoundaryShapes.IsExportReference(signature.ReturnSignatureType))
            {
                return "JSExport currently supports primitive scalars, DateTime, DateTimeOffset, their nullables, string, object, Exception, primitive number arrays such as byte[] or double[], string[], JSObject[], object[], JSObject, or void results and the same parameters";
            }
        }
        else
        {
            if (_asyncResults.Validate(asyncReturn, "JSExport") is { } result) return result;
            if (signature.ParameterSignatureTypes.Any(type => !JavaScriptBoundaryShapes.IsJavaScriptScalar(type) && !JavaScriptBoundaryShapes.IsExportReference(type)))
            {
                return "asynchronous JSExport currently supports primitive scalar, DateTime, DateTimeOffset, nullable, string, object, Exception, primitive number array, string[], JSObject[], object[], or JSObject parameters";
            }
        }
        return _marshalAs.Validate(signature, marshalAs, _ => null);
    }
}
