// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.IO.Pipes;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Makes pipes that only processes of this user can open.</summary>
internal sealed class UserPipeCreator(IPipeFileLocator files) : IPipeCreator
{
    // The one that is served and the one that waits.
    private const int Instances = 2;

    private readonly IPipeFileLocator _files = files ?? throw new ArgumentNullException(nameof(files));

    public NamedPipeServerStream Create(string name, bool first)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        // On Windows who may open the first pipe of a name may open every later one, so the first has to be ours.
        var options = PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous | (first ? PipeOptions.FirstPipeInstance : PipeOptions.None);
        var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, Instances, PipeTransmissionMode.Byte, options);
        // There .NET refuses another user only once he has connected. .NET 11 also closes the socket's file to him, and .NET 10, where nwc
        // runs from its DLL, leaves it open to everybody.
        if (!OperatingSystem.IsWindows() && _files.Locate(name) is { } file)
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return pipe;
    }
}
