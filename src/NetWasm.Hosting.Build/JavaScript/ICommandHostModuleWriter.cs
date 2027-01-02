// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface ICommandHostModuleWriter
{
    /// <summary>Completes the bundle of a command's host with the files of its build.</summary>
    string Write(string bundle, IReadOnlyList<PageHostFile> files);
}
