// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>
/// What the file beside an edit's core module says of its names, as JSON. A page asks for them by their digests, and whoever places
/// them would have to read them all again: a large program has 100 MB.
/// </summary>
/// <param name="Types">Null if the program has no type names, or those in place stay because the edit did not change them. As for the methods.</param>
internal sealed record NameDigests(NameDigest? Types, NameDigest? Methods)
{
    public const string Suffix = ".names.json";
}

internal sealed record NameDigest(long Length, string Sha256);
