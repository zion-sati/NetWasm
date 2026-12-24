// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface IInitializationCheckWriter
{
    // The instructions that check the initialization of the type whose static field the access names.
    IReadOnlyList<CilInstruction> Write(CilInstruction access);
}
