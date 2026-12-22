// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.JavaScriptInterop;

// Says why a Task's or ValueTask's result cannot cross a JavaScript boundary, or null when it can.
public interface IJavaScriptAsyncResultValidator
{
    string? Validate(JavaScriptAsyncReturn asyncReturn, string declaration);
}
