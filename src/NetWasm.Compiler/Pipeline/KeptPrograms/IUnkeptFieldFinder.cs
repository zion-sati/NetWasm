// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal interface IUnkeptFieldFinder
{
    // A field the edited methods name and the kept program does not have, or null where it has them all.
    EntityKey? Find(ReachableProgram program, EditedMethods analyzed);
}
