// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IFirstArgumentReadDetector
{
    // Whether the method reads, writes or takes the address of its first argument, an instance method's this; true where its
    // body is unknown.
    bool Reads(MethodInstanceModel method);
}
