// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.IO;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>On Linux and macOS a program with more rights runs as another user, whom the pipe refuses.</summary>
internal sealed class SameUserRightsChecker : IClientRightsChecker
{
    public bool Check(Stream client) => true;
}
