// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>How JavaScript calls into the program: what starts the call, what it passes first and what ends it.</summary>
/// <param name="Helper">The function that starts it.</param>
/// <param name="Start">Its call, up to the name, the given arguments' count and the declared one.</param>
/// <param name="Arguments">The Wasm arguments before the call's own.</param>
/// <param name="End">The statements that end the call, also after a failure.</param>
public sealed record HostCallEntry(HostHelper Helper, string Start, ImmutableArray<string> Arguments, string End)
{
    /// <summary>A [JSExport]'s.</summary>
    public static HostCallEntry Export { get; } =
        new(new("host-export-call.mjs", "enterExport"), "const leave = enterExport(host", [], "leave(); host.turn();");

    /// <summary>A delegate's, in a function whose maker has the delegate's handle in `callback`.</summary>
    public static HostCallEntry Callback { get; } =
        new(new("host-callbacks.mjs", "enterCallback"), "enterCallback(host, callback", ["callback.handle"], "host.turnLater();");
}
