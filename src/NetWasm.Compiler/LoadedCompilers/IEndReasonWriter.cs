// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal interface IEndReasonWriter
{
    // Leaves why a loaded compiler ended for the next build to tell. The first line is told. The first reason stays: who comes later knows less.
    void Write(string notePath, string reason);
}
