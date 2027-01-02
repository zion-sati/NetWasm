// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using System.Text.RegularExpressions;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Imports a function or a class by name from the app's module, so that the bundler stops the build for one the module lacks
/// and drops those the program does not use. A module given at the start is asked for them then, by a helper.
/// </summary>
public sealed partial class ServedFunctionCalleeWriter : IServedFunctionCalleeWriter
{
    /// <summary>What asks a given module for a function.</summary>
    public static HostHelper SuppliedFunction { get; } = new("host-served-functions.mjs", "suppliedFunction") { ReadsModules = true };

    /// <summary>What asks a given module for a class.</summary>
    public static HostHelper SuppliedClass { get; } = new("host-served-classes.mjs", "suppliedClass") { ReadsModules = true };

    private readonly HostHelper _supplied;

    public ServedFunctionCalleeWriter(HostHelper supplied) =>
        _supplied = supplied ?? throw new ArgumentNullException(nameof(supplied));

    public HostExpression Write(ServedWasiInterface served, string functionName)
    {
        ArgumentNullException.ThrowIfNull(served);
        ArgumentException.ThrowIfNullOrEmpty(functionName);
        if (served.ModuleUrl is not { } url)
        {
            return new($"{_supplied.Name}(wasi.modules, \"{JsonEncodedText.Encode(served.Name)}\", \"{JsonEncodedText.Encode(functionName)}\")",
                [_supplied]);
        }
        var alias = $"{NotOfAnIdentifier().Replace(served.Name, "_")}_{functionName}";
        return new(alias, [new(url, functionName) { Alias = alias }]);
    }

    [GeneratedRegex("[^A-Za-z0-9]")]
    private static partial Regex NotOfAnIdentifier();
}
