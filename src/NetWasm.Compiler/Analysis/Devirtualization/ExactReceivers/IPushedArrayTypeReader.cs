// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IPushedArrayTypeReader
{
    // The SZ array type an instruction pushes, from what it reads or creates; `arrayLocals` are locals known to hold one.
    CliTypeIdentity? Read(CilMethodBody body, CilInstruction instruction, IReadOnlyDictionary<int, CliTypeIdentity> arrayLocals);
}
