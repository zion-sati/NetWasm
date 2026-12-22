// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Reads the type of a state machine's builder, its <>t__builder field; null when it has none.
internal interface IStateMachineBuilderReader
{
    CliTypeIdentity? Read(MetadataReader reader, TypeDefinitionHandle machine, SignatureTypeProvider signatures);
}
