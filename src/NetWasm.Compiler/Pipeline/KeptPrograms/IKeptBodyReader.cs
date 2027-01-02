// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads what the body writer wrote, with the facts kept beside it.</summary>
internal interface IKeptBodyReader
{
    CilMethodBody Read(MethodInstanceModel method, MethodBodyFacts facts, KeptProgramReader reader);
}
