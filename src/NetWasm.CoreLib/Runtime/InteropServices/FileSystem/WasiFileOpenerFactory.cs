// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices.WebAssembly;

namespace System.Runtime.InteropServices.FileSystem;

// Makes an opener over the calls of one open.
internal interface IWasiFileOpenerFactory
{
    IFileOpener Create(IWasiOpenAtCall openAt, IWasiStatCall stat);
}

internal sealed class WasiFileOpenerFactory(IWasiPathResolver paths, IWasiDescriptorDropCall drop) : IWasiFileOpenerFactory
{
    private readonly IWasiPathResolver _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    private readonly IWasiDescriptorDropCall _drop = drop ?? throw new ArgumentNullException(nameof(drop));

    public IFileOpener Create(IWasiOpenAtCall openAt, IWasiStatCall stat) => new WasiFileOpener(_paths, openAt, stat, _drop);
}
