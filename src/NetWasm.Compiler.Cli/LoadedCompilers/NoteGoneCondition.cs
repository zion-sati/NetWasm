// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Holds if the project's file is gone or names another loaded compiler: this one's files are not its own any more.</summary>
internal sealed class NoteGoneCondition(string notePath, string name, ILoadedCompilerNoteReader notes) : IEndingCondition
{
    private readonly string _notePath = notePath ?? throw new ArgumentNullException(nameof(notePath));
    private readonly string _name = name ?? throw new ArgumentNullException(nameof(name));
    private readonly ILoadedCompilerNoteReader _notes = notes ?? throw new ArgumentNullException(nameof(notes));

    public string? Reason => null;

    public bool Holds() => _notes.Read(_notePath)?.Name != _name;
}
