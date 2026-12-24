// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Says why a JSExport's signature cannot cross the boundary, or null when it can.
public interface IJavaScriptExportSignatureValidator
{
    string? Validate(MethodSignatureModel signature, JavaScriptMarshalAs marshalAs);
}
