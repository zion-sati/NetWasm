// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// A settled value takes the types a synchronous call returns: an import's is copied (string, arrays) or wrapped
// (JSObject) as it arrives, and the host reads an export's from the completed task as it reads a synchronous
// result.
public sealed class JavaScriptAsyncResultValidator : IJavaScriptAsyncResultValidator
{
    public string? Validate(JavaScriptAsyncReturn asyncReturn, string declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        return asyncReturn.ResultType is not { } result || JavaScriptBoundaryShapes.IsJavaScriptScalar(result) || JavaScriptBoundaryShapes.IsString(result) ||
               JavaScriptBoundaryShapes.IsValueArray(result) || JavaScriptBoundaryShapes.IsJSObject(result) || JavaScriptBoundaryShapes.IsReturnedHandleValue(result)
            ? null
            : $"{declaration} Task and ValueTask results currently support primitive scalars, DateTime, DateTimeOffset, their nullables, string, object, Exception, primitive number arrays, string[], JSObject[], object[], or JSObject";
    }
}
