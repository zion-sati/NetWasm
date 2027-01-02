// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshFieldStateReader
{
    // What an ldfld pushes, its object still on the stack.
    FreshValue? Read(FreshObjectState state, CilInstruction load);
}
