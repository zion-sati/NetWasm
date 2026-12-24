// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tasks.Artifacts;

internal interface IArtifactPathResolver
{
    // The path, relative to the base directory if it is relative, as the file system resolves it. MSBuild and the
    // operating system can name one file through a symbolic link or by its target (macOS's /var and /tmp link to
    // /private/var and /private/tmp), so artifact paths are compared and made relative only in this form.
    string Resolve(string path, string? baseDirectory = null);
}
