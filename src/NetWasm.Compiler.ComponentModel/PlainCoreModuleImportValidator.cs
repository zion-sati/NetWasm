// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Raw;

namespace NetWasm.Compiler.ComponentModel;

public interface IPlainCoreModuleImportValidator
{
    void Validate(string modulePath);
}

// A plain core module imports only its world's functions, under the Component Model's standard
// core names (cm32p2|interface or cm64p2|interface), and the host's random bits that seed
// randomized hashing (netwasm:runtime/random@1#get-random-u64, under the same names): no WASI
// interface, no Component Model built-in and nothing else of the reserved netwasm:runtime.
public sealed class PlainCoreModuleImportValidator(
    IByteFileReader files,
    IWasmFunctionImportReader functionImports) : IPlainCoreModuleImportValidator
{
    private readonly IByteFileReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IWasmFunctionImportReader _functionImports =
        functionImports ?? throw new ArgumentNullException(nameof(functionImports));

    public void Validate(string modulePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        if (_functionImports.Read(_files.Read(modulePath)) is not { } imports)
        {
            throw ComponentException.Invalid("a plain core module's imports must be functions of scalar core types");
        }
        var forbidden = imports
            .Select(import => import.Identity)
            .FirstOrDefault(identity => !IsWorldFunction(identity.Module) && !IsHostRandom(identity));
        if (forbidden is not null)
        {
            throw ComponentException.Invalid(
                $"a plain core module imports only its world's functions, but it imports '{forbidden.Module}#{forbidden.Name}'");
        }
    }

    private const string HostRandomInterface = "netwasm:runtime/random@1";
    private const string HostRandomFunction = "get-random-u64";

    private static bool IsWorldFunction(string module)
    {
        var separator = module.IndexOf('|', StringComparison.Ordinal);
        return separator > 0 &&
            module[..separator] is "cm32p2" or "cm64p2" &&
            !module.AsSpan(separator + 1).StartsWith("wasi:", StringComparison.Ordinal) &&
            !module.AsSpan(separator + 1).StartsWith("netwasm:runtime/", StringComparison.Ordinal);
    }

    private static bool IsHostRandom(RawCanonicalImportIdentity identity) =>
        identity.Name == HostRandomFunction &&
        identity.Module is "cm32p2|" + HostRandomInterface or "cm64p2|" + HostRandomInterface;
}
