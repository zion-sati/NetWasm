// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.WebAssembly;

namespace System.Runtime.InteropServices.FileSystem;

// The host's calls of an open, each started and not waited for.

internal interface IWasiOpenAtStarter
{
    IStartedOpenAt Start(int directory, string path, byte openFlags, byte descriptorFlags);
}

internal interface IWasiStatStarter
{
    IStartedStat Start(int descriptor);
}

// It follows a symbolic link.
internal interface IWasiStatAtStarter
{
    IStartedStat Start(int directory, string path);
}

// A call the host has. It uses the call's buffers until the call has ended: only then may the answer be read and the call be
// disposed.
internal interface IStartedCall : IDisposable
{
    int Status { get; }
}

internal interface IStartedOpenAt : IStartedCall
{
    FileSystemError Read(out int descriptor);
}

internal interface IStartedStat : IStartedCall
{
    FileSystemError Read(out FileSystemEntryStatus status);
}
