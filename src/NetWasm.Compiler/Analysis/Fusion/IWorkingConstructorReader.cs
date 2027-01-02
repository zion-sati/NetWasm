// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IWorkingConstructorReader
{
    // The constructor a newobj runs where it does more than fill the object, as checking its arguments, and keeps the object
    // to itself; else null.
    MethodInstanceModel? Read(CilInstruction instruction);
}
