// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>Finds an import or export with a parameter or result type the generated host does not convert.</summary>
public sealed class UnsupportedInteropTypeFinder : IUnsupportedHostFeatureFinder
{
    private static readonly string[] Scalars =
        ["bool", "i8", "u8", "char", "i16", "u16", "i32", "u32", "i64", "u64", "i52", "f32", "f64", "date"];

    private static readonly FrozenSet<string> Converted =
        new[] { "void", "memory-view" }.Concat(Scalars).Concat(Scalars.Select(type => type + "?"))
            .Concat(HostHandleTypes.All.Keys).Concat(HostNumberArrays.All.Keys).Concat(HostMemoryViews.All.Keys)
            .ToFrozenSet(StringComparer.Ordinal);

    // Only an import takes delegates and gives subscriptions.
    private static readonly string[] Owned = [HostCallbackTypes.Argument, HostCallbackTypes.Subscription];
    private static readonly string[] OwningResults = [HostCallbackTypes.Subscription, HostCallbackTypes.Promise];

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        foreach (var import in request.Interop.Imports)
        {
            if (Unconverted(import.Parameters.Except(Owned), OwningResults.Contains(import.Result) ? "void" : import.Result) is { } type)
                return $"[JSImport] {import.Module}.{import.Name} uses the type {type}";
        }
        foreach (var callback in request.Interop.Callbacks)
        {
            if (Unconverted(callback.Parameters, callback.Result) is { } type)
                return $"a delegate of [JSImport] {callback.Module}.{callback.ImportName} uses the type {type}";
        }
        foreach (var export in request.Interop.Exports)
        {
            if (Unconverted(export.Parameters, export.Result) is { } type)
                return $"[JSExport] {export.Name} uses the type {type}";
        }
        return null;
    }

    private static string? Unconverted(IEnumerable<string> parameters, string result) =>
        parameters.Append(result).FirstOrDefault(type => !Converted.Contains(type));
}
