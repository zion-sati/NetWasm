// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NetWasm.Compiler.ComponentModel.Debugging;

namespace NetWasm.Compiler.ComponentModel.Raw;

/// <summary>
/// The id is a hash of what a host is written from: the interop manifest, the functions the module imports, and the
/// version of the host's code. An edit that changes none of them keeps the id, and so the host.
/// </summary>
public sealed class ModuleInterfaceSectionWriter : IModuleInterfaceSectionWriter
{
    // Two builds of one app are told apart, so half a digest is enough.
    private const int IdBytes = 16;

    private readonly IWasmFunctionImportReader _imports;

    public ModuleInterfaceSectionWriter(IWasmFunctionImportReader imports) =>
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));

    public void Write(string modulePath, ModuleHostInterface host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        ArgumentNullException.ThrowIfNull(host);
        var module = File.ReadAllBytes(modulePath);
        File.WriteAllBytes(modulePath, WasmCustomSections.Replace(
            module,
            name => name == ModuleHostInterface.SectionName,
            [new(ModuleHostInterface.SectionName, Encoding.UTF8.GetBytes(Id(module, host)))]));
    }

    private string Id(byte[] module, ModuleHostInterface host)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Append(string text) => hash.AppendData(Encoding.UTF8.GetBytes(text + "\0"));
        Append(host.HostVersion);
        // A module whose types this reader does not know has the general host, which reads the manifest itself.
        foreach (var import in _imports.Read(module) ?? [])
        {
            Append(import.Identity.Module);
            Append(import.Identity.Name);
        }
        hash.AppendData(File.ReadAllBytes(host.InteropManifestPath));
        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, IdBytes));
    }
}
