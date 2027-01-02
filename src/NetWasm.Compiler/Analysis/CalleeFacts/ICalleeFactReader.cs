// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

internal interface ICalleeFactReader
{
    // What a caller's code may take of the method's body, as a text that differs where the code would; null for nothing.
    string? Read(MethodInstanceModel method);
}
