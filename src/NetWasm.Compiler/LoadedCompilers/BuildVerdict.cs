// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

// A build gives the page everything it compiles.
internal sealed class BuildVerdict : IEditVerdict
{
    public bool Keeps(LoadedCompilerAnswer answer) => true;
}
