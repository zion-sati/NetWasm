// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Linq;
using System.Security.Cryptography;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.FastEdits.Environments;

internal sealed class EnvironmentNoter(IEnvironmentDescriber describer) : IEnvironmentNoter
{
    private const int SaltLength = 64;

    private readonly IEnvironmentDescriber _describer = describer ?? throw new ArgumentNullException(nameof(describer));

    public EnvironmentNote Note()
    {
        var all = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(static variable => (string)variable.Key, static variable => (string)variable.Value!);
        var read = _describer.Describe(all).ToArray();
        var salt = RandomNumberGenerator.GetHexString(SaltLength, lowercase: true);
        return new([.. read.Chunk(2).Select(static pair => pair[0])], salt, EnvironmentNote.DigestOf(salt, read));
    }
}
