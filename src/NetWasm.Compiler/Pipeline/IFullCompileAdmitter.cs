// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

internal interface IFullCompileAdmitter
{
    // Throws where this process does not compile a program that the last compile's module cannot serve.
    void Admit();
}
