// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads the interface and function a WIT attribute names; an empty interface means the world.
internal interface IWitNameReader
{
    (string InterfaceName, string FunctionName) Read(MetadataReader reader, CustomAttribute attribute, EntityKey method, string declaration);
}
