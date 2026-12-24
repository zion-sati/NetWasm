// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Finds whether .NET's JSExport generator wrote a wrapper for a method: __Wrapper_<method>_<hash>, marked
// [DebuggerNonUserCode], in the method's own type.
internal interface IGeneratedExportWrapperFinder
{
    bool Find(MetadataReader reader, MethodDefinition method, string methodName);
}
