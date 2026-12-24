// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The assembly the vector types live in: a program's own type of a vector's name is a struct of its own.
internal static class TestCoreLib
{
    internal static readonly AssemblyIdentity Assembly = new(CoreLibrary.Name);
}
