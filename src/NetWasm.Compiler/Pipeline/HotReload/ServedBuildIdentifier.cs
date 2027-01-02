// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A build's ID tells it from the others a program may run, so the build before and all that the edit writes into its module give
// one as good as the module's own digest, which takes reading hundreds of megabytes. A served edit has no registrations, and what
// it writes into a running program's own data is the build ID of the symbols, which counts here.
internal sealed class ServedBuildIdentifier : IServedBuildIdentifier
{
    public string Identify(string from, EditedMethodPatch patch, BuildIdChange? symbols)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(patch);
        if (patch.Bodies.Count == 0 && patch.Appended.IsEmpty && patch.Content.Data.IsEmpty && symbols is null) return from;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(Encoding.UTF8.GetBytes(from));
        // Each kind's count first, and each part's length: no two edits give the same bytes.
        Number(patch.Bodies.Count);
        foreach (var (position, body) in patch.Bodies.OrderBy(static body => body.Key))
        {
            Number(position);
            Add(body);
        }
        Number(patch.Appended.Length);
        foreach (var function in patch.Appended)
        {
            Add(function.Type);
            Add(function.Body);
        }
        Number(patch.Content.Data.Length);
        foreach (var segment in patch.Content.Data)
        {
            Number(segment.Address);
            Add(segment.Data.AsSpan());
        }
        Add(symbols?.To);
        return Convert.ToHexStringLower(hash.GetHashAndReset(), 0, from.Length / 2);

        void Add(ReadOnlySpan<byte> part)
        {
            Number(part.Length);
            hash.AppendData(part);
        }

        void Number(int number)
        {
            Span<byte> bytes = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, number);
            hash.AppendData(bytes);
        }
    }
}
