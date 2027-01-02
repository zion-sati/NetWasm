// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.WebAssembly;
using Layout = System.Runtime.InteropServices.FileSystem.WasiFileSystemLayout;

namespace System.Runtime.InteropServices.FileSystem;

// descriptor, path-flags (symlink-follow), path, open-flags, descriptor-flags.
internal sealed class WasiOpenAtStarter(ICanonicalBufferAllocator allocator) : IWasiOpenAtStarter
{
    private readonly ICanonicalBufferAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

    public IStartedOpenAt Start(int directory, string path, byte openFlags, byte descriptorFlags)
    {
        var pointer = Layout.Pointer;
        var lowered = CanonicalAbi.LowerString(path);
        var parameters = _allocator.Allocate(Layout.OpenAtParametersSize, pointer);
        CanonicalAbi.WriteInt32(parameters.Address, 0, directory);
        CanonicalAbi.WriteByte(parameters.Address, 4, 1);
        Layout.WriteString(parameters.Address + 8, lowered);
        CanonicalAbi.WriteByte(parameters.Address, 8 + pointer * 2, openFlags);
        CanonicalAbi.WriteByte(parameters.Address, 9 + pointer * 2, descriptorFlags);
        return new Started(lowered, parameters, _allocator.Allocate(Layout.SmallResultSize, pointer));
    }

    private sealed class Started(CanonicalBuffer path, CanonicalBuffer parameters, CanonicalBuffer result) : IStartedOpenAt
    {
        public int Status { get; } = WasiFileSystemImports.OpenAt(parameters.Address, result.Address);

        public FileSystemError Read(out int descriptor)
        {
            var error = Layout.ReadResult(result.Address, Layout.Pointer);
            descriptor = error == FileSystemError.None ? CanonicalAbi.ReadInt32(result.Address, Layout.Pointer) : 0;
            return error;
        }

        public void Dispose()
        {
            result.Dispose();
            parameters.Dispose();
            path.Dispose();
        }
    }
}

internal sealed class WasiStatStarter(ICanonicalBufferAllocator allocator) : IWasiStatStarter
{
    private readonly ICanonicalBufferAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

    public IStartedStat Start(int descriptor)
    {
        var result = _allocator.Allocate(Layout.StatResultSize, 8);
        return new WasiStartedStat(WasiFileSystemImports.Stat(descriptor, result.Address), default, result);
    }
}

internal sealed class WasiStatAtStarter(ICanonicalBufferAllocator allocator) : IWasiStatAtStarter
{
    private readonly ICanonicalBufferAllocator _allocator = allocator ?? throw new ArgumentNullException(nameof(allocator));

    public IStartedStat Start(int directory, string path)
    {
        var lowered = CanonicalAbi.LowerString(path);
        var result = _allocator.Allocate(Layout.StatResultSize, 8);
        return new WasiStartedStat(
            WasiFileSystemImports.StatAt(directory, 1, lowered.Address, lowered.Length, result.Address), lowered, result);
    }
}

// A stat has no path to keep.
internal sealed class WasiStartedStat(int status, CanonicalBuffer path, CanonicalBuffer result) : IStartedStat
{
    public int Status { get; } = status;

    public FileSystemError Read(out FileSystemEntryStatus status)
    {
        var error = Layout.ReadResult(result.Address, 8);
        status = error == FileSystemError.None ? Layout.ReadStat(result.Address + 8) : default;
        return error;
    }

    public void Dispose()
    {
        result.Dispose();
        path.Dispose();
    }
}
