// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IHeldCompileReader
{
    // Reads what the next compile with these options needs of the last one, or none where no whole one is kept.
    HeldCompile? Read(CompilerOptions options);
}
