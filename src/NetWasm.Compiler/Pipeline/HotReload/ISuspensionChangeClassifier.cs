// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ISuspensionChangeClassifier
{
    // Whether every call that waits at one of the places a method had goes on where it should in the method as it is now.
    bool Keeps(ImmutableArray<SuspensionPoint> before, ImmutableArray<SuspensionPoint> now);
}
