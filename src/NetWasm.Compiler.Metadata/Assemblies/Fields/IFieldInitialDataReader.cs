// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

// Reads the initial data of the fields the image holds data for, once every type is read.
internal interface IFieldInitialDataReader
{
    void Read(PEReader image, AssemblyDefinitions definitions);
}
