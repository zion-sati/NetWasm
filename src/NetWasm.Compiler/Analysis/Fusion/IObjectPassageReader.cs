// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IObjectPassageReader
{
    // The call that takes the object of exactly this type that the instruction at `load` pushed, when its callee does no
    // more with the object than ParameterUseSummary allows and does not return it; null otherwise.
    ObjectCall? Read(ObjectReplacementMethod method, int load, CliTypeIdentity exactType);
}
