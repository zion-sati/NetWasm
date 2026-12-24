// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IConstantStringMethodReader
{
    // The one string a call of the method gives and all it does; null for a method that does anything else.
    string? Read(MethodInstanceModel method);
}
