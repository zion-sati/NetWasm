// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshValueLoadReader
{
    // The instruction that pushes the value the field load gives where the state holds; null when none does.
    FreshFieldLoad? Read(CilMethodBody body, FreshObjectState state, CilInstruction load, FreshValue? value);
}
