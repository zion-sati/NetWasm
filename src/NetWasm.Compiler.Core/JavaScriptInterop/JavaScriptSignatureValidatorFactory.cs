// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Composes the validators of a JavaScript boundary's signatures, which the compiler's validator and the metadata reader, which
// decides whether a library's generated binding is NetWasm interop, both take, so one rule applies.
public static class JavaScriptSignatureValidatorFactory
{
    public static IJavaScriptExportSignatureValidator CreateExports() =>
        new JavaScriptExportSignatureValidator(new JavaScriptAsyncResultValidator(), new JavaScriptMarshalAsValidator(new JavaScriptMarkerMismatchFinder()));

    public static IJavaScriptImportSignatureValidator CreateImports() =>
        new JavaScriptImportSignatureValidator(new JavaScriptAsyncResultValidator(), new JavaScriptMarshalAsValidator(new JavaScriptMarkerMismatchFinder()),
            new JavaScriptImportCallbackValidator());
}
