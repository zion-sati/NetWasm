// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IHeldCompileKeeper
{
    // Holds the compile kept in the directory, as it is read, where it was not read yet.
    void Hold(string directory, Func<HeldCompile?> read);
}
