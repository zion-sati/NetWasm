// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

public interface IHostParameterWriter
{
    /// <summary>
    /// Writes how an export's argument of an interop type crosses into the program, or null for a type it does not take.
    /// </summary>
    /// <param name="type">The interop type.</param>
    /// <param name="argument">The JavaScript argument.</param>
    /// <param name="variable">A name for the Wasm value, free to use with a suffix.</param>
    HostParameter? Write(string type, string argument, string variable);
}

/// <param name="Variables">The variables that hold the argument's Wasm values, in order.</param>
/// <param name="Lower">The statement that sets them.</param>
/// <param name="Release">The statement that runs when the call ends, or null.</param>
/// <param name="Abandon">The statement that runs when the call fails before it enters the program, or null.</param>
/// <param name="Helpers">The helpers the statements call.</param>
public sealed record HostParameter(ImmutableArray<string> Variables, string Lower, string? Release, string? Abandon,
    ImmutableArray<HostHelper> Helpers);
