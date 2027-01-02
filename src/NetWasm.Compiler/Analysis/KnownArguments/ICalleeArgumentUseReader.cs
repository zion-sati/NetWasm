// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface ICalleeArgumentUseReader
{
    // The uses (IKnownArgumentUseFinder) of the argument's value on entry in the callee's body, and of no value the callee
    // stores to it. None where the body takes the argument's address, where there is no body to read, and where the body
    // has no ret: such a callee leaves only by throwing (as the throw helpers do), so it runs at most once on the way out
    // and gets no copy.
    ImmutableArray<KnownArgumentUse> Read(MethodInstanceModel callee, int argument);
}
