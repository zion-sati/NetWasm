// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IHeldCompileTaker
{
    // What is held of the compile that is kept on the disk now, or none. It is held no longer.
    HeldCompile? Take();
}
