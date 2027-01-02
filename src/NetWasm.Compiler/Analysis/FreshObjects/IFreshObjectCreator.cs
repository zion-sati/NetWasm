// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshObjectCreator
{
    // The state after a newobj: its arguments taken, and the object pushed, with what its constructor leaves in its fields
    // where that is known.
    FreshObjectState Create(FreshObjectMethod method, FreshObjectState state, CilInstruction creation);
}
