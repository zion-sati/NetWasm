// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Sessions;

namespace NetWasm.FastEdits.Hosting;

internal sealed class SessionComposer(IServerWriter server) : ISessionComposer
{
    private readonly IServerWriter _server = server ?? throw new ArgumentNullException(nameof(server));

    public (ISessionOpener Opener, IEditLoop Edits) Compose(SessionNote first)
    {
        ArgumentNullException.ThrowIfNull(first);
        AssemblyLoadContext.Default.Resolving += new BuildAssemblyResolver(first.CompilerFolder, first.BuildFolder).Load;
        return Create(first);
    }

    // Everything from here on needs the C# compiler.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (ISessionOpener Opener, IEditLoop Edits) Create(SessionNote first) => HostComposition.Create(first, _server);
}
