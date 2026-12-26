// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal interface IKeptProgramDeserializerFactory
{
    // The analyzer reads the kept bodies something asks for.
    IKeptProgramDeserializer Create(IKeptMethodAnalyzer analyzer, IMethodRepository methods);
}
