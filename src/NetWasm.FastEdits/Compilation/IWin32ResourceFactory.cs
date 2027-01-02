// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.FastEdits.Compilation;

internal interface IWin32ResourceFactory
{
    // The version, manifest and icon that the C# compiler puts into the assembly.
    Stream Create(GeneratedProject project);
}
