// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Says why a [JSMarshalAs<T>] marker does not fit its parameter or result, or null when every one fits. Invoke gives a
// delegate's Invoke signature, or null for a type that is no delegate.
public interface IJavaScriptMarshalAsValidator
{
    string? Validate(MethodSignatureModel signature, JavaScriptMarshalAs marshalAs, Func<CliTypeIdentity, MethodSignatureModel?> invoke);
}
