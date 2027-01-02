// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface IGeneratedRegexSourceWriter
{
    // C# that declares each call's regex and the method the call calls instead.
    string Write(IEnumerable<ConstantRegexCall> calls);
}
