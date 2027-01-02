// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshSlotWriter
{
    // The state after the value on the stack is stored to a local or argument.
    FreshObjectState Write(FreshObjectMethod method, FreshObjectState state, Slot slot);
}
