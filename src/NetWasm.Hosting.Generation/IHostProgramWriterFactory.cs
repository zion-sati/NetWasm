// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostProgramWriterFactory
{
    /// <summary>Creates the writer for programs with an interop contract's layout and status values.</summary>
    /// <param name="interop">The contract.</param>
    /// <param name="helperFolder">The specifier of the hosting sources' folder, without a slash at its end.</param>
    IHostProgramWriter Create(HostInteropManifest interop, string helperFolder);
}
