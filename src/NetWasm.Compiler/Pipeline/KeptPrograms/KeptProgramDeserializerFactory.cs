// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptProgramDeserializerFactory : IKeptProgramDeserializerFactory
{
    // As the serializer's parts are registered.
    public IKeptProgramDeserializer Create(IKeptMethodAnalyzer analyzer, IMethodRepository methods) => new KeptProgramDeserializer(
    [
        new KeptStartReader(methods), new KeptTypesReader(), new KeptReflectionReader(), new KeptCallsReader(), new KeptMethodFactsReader(),
        new KeptInteropReader(methods), new KeptMethodsReader(analyzer, new KeptInstructionReader(), new KeptBodyReader(new KeptInstructionReader())),
    ]);
}
