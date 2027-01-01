// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

internal interface IDefaultStructReadFinder
{
    // The instructions, by position, that take the place of the field reads of the parameters known to be a struct's
    // default; receiver is the first declared parameter's argument.
    IReadOnlyDictionary<int, CilInstruction> Find(ManagedMethodBody method, int receiver, ScalarConstant?[] known);
}
