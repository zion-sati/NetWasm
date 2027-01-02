// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface ICommandRunDeclarationWriter
{
    /// <summary>
    /// Writes the TypeScript declarations of a command's module: <c>run()</c>, and the file mounts of a program that has them.
    /// </summary>
    string Write(bool fileMounts);
}
