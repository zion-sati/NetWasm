// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IReceiverStaticTypeReader
{
    CliTypeIdentity? Read(MethodInstanceModel method, CilMethodBody body, CilInstruction receiver);
}
