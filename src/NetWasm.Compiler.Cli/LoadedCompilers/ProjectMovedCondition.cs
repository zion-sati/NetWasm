// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class ProjectMovedCondition(string folder, IProjectFolderChecker folders) : IEndingCondition
{
    private readonly string _folder = folder ?? throw new ArgumentNullException(nameof(folder));
    private readonly IProjectFolderChecker _folders = folders ?? throw new ArgumentNullException(nameof(folders));

    public string? Reason => null;

    public bool Holds() => !_folders.Check(_folder);
}
