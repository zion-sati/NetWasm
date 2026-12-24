// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// The JavaScript runtime every raw browser host of a release shares: fixed
/// facade modules over the hosting sources. A project bundles all of them into
/// content-hashed files that are the same in every project, so a page and its
/// workers download one copy. An entry imports the modules it uses by their
/// <c>netwasm:runtime/</c> specifiers.
/// </summary>
internal static partial class JavaScriptRuntime
{
    public const string Page = "page";
    public const string Worker = "worker";
    public const string WorkerClient = "worker-client";
    public const string ManifestValidator = "manifest-validator";
    public const string Filesystem = "filesystem";
    public const string Http = "http";

    private const string SpecifierPrefix = "netwasm:runtime/";

    public static string Specifier(string module) => SpecifierPrefix + module;

    public static string Quoted(string module) => JsonSerializer.Serialize(Specifier(module), HostingBuildJsonContext.Default.String);

    /// <summary>The runtime modules a generated entry's import statements name.</summary>
    public static ImmutableArray<string> FindImports(string source) =>
        [.. RuntimeImport().Matches(source).Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    [GeneratedRegex("\"netwasm:runtime/([a-z][a-z0-9-]*)\"")]
    private static partial Regex RuntimeImport();
}
