// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface INullAnswerReader
{
    // Null where the static method's code does not start with a test of an argument that leads to one answer.
    NullAnswer? Read(MethodInstanceModel callee);
}
