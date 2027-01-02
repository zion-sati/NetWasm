// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// One assembly's value types and their instance fields, and its delegate types. Missed: a type was asked for that another assembly
// declares.
internal interface IAssemblyStructSource : INativeStructSource
{
    bool Missed { get; set; }
}
