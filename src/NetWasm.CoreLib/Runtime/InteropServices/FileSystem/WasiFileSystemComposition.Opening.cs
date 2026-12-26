// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.Concurrency;
using System.Runtime.InteropServices.WebAssembly;

namespace System.Runtime.InteropServices.FileSystem;

internal static partial class WasiFileSystemComposition
{
    private static IWaitingFileOpener? s_waitingFileOpener;

    // Kept here, not in the file system's object, so that a program that opens no file this way has no field for it.
    internal static IWaitingFileOpener WaitingFileOpener => s_waitingFileOpener ??= CreateWaitingFileOpener();

    private static AdoptingFileOpener CreateWaitingFileOpener()
    {
        var subtasks = new SubtaskStateWaiter();
        var drop = new WasiDescriptorDropCall();
        return new AdoptingFileOpener(
            new ParentCheckingFileOpener(
                new WasiWaitingFileOpener(
                    new WasiFileOpenerFactory(Paths(), drop),
                    new WasiOpenAtStarter(Allocator()),
                    new WasiStatStarter(Allocator()),
                    drop,
                    subtasks),
                Paths(),
                new WasiStatAtStarter(Allocator()),
                subtasks),
            new SafeFileHandleAdopter());
    }
}
