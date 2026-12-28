// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Security.Cryptography;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal sealed class LoadedCompilerStarter(CompilerProgram program, IMemoryRoomChecker memory, IPipeNameChecker names, IProcessStarter processes, ILoadedCompilerNoteWriter notes) : ILoadedCompilerStarter
{
    private readonly CompilerProgram _program = program ?? throw new ArgumentNullException(nameof(program));
    private readonly IMemoryRoomChecker _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly IPipeNameChecker _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IProcessStarter _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly ILoadedCompilerNoteWriter _notes = notes ?? throw new ArgumentNullException(nameof(notes));

    public void Start(NwcArguments arguments, string notePath, string serverPath)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (!_memory.Check(notePath, arguments.Single(LoadedCompilerOptions.EditFolder))) return;
        var name = RandomNumberGenerator.GetHexString(LoadedCompilerNote.NameLength, lowercase: true);
        // It would end at once, and so would the next build's.
        if (!_names.Check(name)) return;
        var start = new LoadedCompilerStart(name, notePath, serverPath, _program, LoadedCompilerOptions.CommandLineOfTheCompile(arguments));
        // Named by the nwc that starts it, so that no build finds the project without the file while one starts.
        if (_processes.Start(LoadedCompilerCliCommand.Argument, JsonSerializer.Serialize(start, LoadedCompilerStartJsonContext.Default.LoadedCompilerStart)) is { } process)
            _notes.Write(notePath, new(start.Name, process));
    }
}
