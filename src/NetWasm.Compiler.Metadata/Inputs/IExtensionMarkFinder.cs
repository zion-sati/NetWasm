// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// Finds the attribute that the C# compiler puts on an assembly which has an extension method, and on its class, among the attributes of
/// either; nil where there is none.
/// </summary>
internal interface IExtensionMarkFinder
{
    CustomAttributeHandle Find(MetadataReader reader, CustomAttributeHandleCollection attributes);
}
