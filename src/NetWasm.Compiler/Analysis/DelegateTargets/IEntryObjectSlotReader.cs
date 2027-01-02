// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DelegateTargets;

internal interface IEntryObjectSlotReader
{
    // The locals the body stores an object to, never null, before anything but copies of constants and slots to locals,
    // and which hold only that object from then on.
    ImmutableHashSet<(bool IsArgument, int Index)> Read(CilMethodBody body);
}
