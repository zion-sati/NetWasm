// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ISourceMethodNamer
{
    // The type and name of the method the source has, for a method the C# compiler may have made of it.
    string Name(MethodInstanceModel method);
}
