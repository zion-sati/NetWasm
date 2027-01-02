// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEnumAnswerReader
{
    // What the compiler writes in place of a call of the method, where that is one of System.Enum's own. Null for any other.
    RuntimeIntrinsic? Read(MethodInstanceModel method, IRuntimeIntrinsicRegistry intrinsics);
}
