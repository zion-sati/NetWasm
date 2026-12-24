// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Says why a JSImport cannot take the callbacks its signature does, or null when it can.
public interface IJavaScriptImportCallbackValidator
{
    string? Validate(MethodSignatureModel signature, bool isPromise, Func<CliTypeIdentity, MethodSignatureModel?> invoke);
}
