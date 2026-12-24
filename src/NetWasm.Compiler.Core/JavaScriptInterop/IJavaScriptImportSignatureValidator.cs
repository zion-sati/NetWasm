// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Says why a JSImport's signature cannot cross the boundary, or null when it can. Invoke gives a delegate parameter's Invoke
// signature, or null for a type that is no delegate.
public interface IJavaScriptImportSignatureValidator
{
    string? Validate(MethodSignatureModel signature, JavaScriptMarshalAs marshalAs, bool isPromise,
        Func<CliTypeIdentity, MethodSignatureModel?> invoke);
}
