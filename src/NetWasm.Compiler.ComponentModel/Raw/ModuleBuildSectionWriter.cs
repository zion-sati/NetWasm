// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NetWasm.Compiler.ComponentModel.Debugging;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// The id is a hash of the main module and its pieces, so the same code always has the same id. A piece imports functions of
/// the main module by number, and the host refuses one whose id differs from the main module's.
/// </summary>
public sealed class ModuleBuildSectionWriter : IModuleBuildSectionWriter
{
    /// <summary>The custom section with the id.</summary>
    public const string SectionName = "netwasm.build";

    // Two builds of one app are told apart, so half a digest is enough.
    private const int IdBytes = 16;

    public void Write(string modulePath, ImmutableArray<string> piecePaths)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        if (piecePaths.IsDefault) throw new ArgumentException("The pieces are uninitialized.", nameof(piecePaths));
        var files = piecePaths.Insert(0, modulePath)
            .Select(path => (Path: path, Module: WasmCustomSections.Replace(File.ReadAllBytes(path), IsBuildSection, [])))
            .ToArray();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (_, module) in files) hash.AppendData(SHA256.HashData(module));
        var id = Encoding.UTF8.GetBytes(Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, IdBytes)));
        foreach (var (path, module) in files)
        {
            File.WriteAllBytes(path, WasmCustomSections.Replace(module, IsBuildSection, [new(SectionName, id)]));
        }
    }

    private static bool IsBuildSection(string name) => name == SectionName;
}
