// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NetWasm.UpstreamTests;

/// <summary>
/// Copies a suite's upstream files from a dotnet/runtime checkout into the suite's <c>upstream/</c> directory, then
/// makes NetWasm's two kinds of change: named cultures go through <c>UpstreamCulture.Get</c>, and the manifest's
/// replacements are applied.
/// </summary>
internal static class UpstreamSync
{
    public const string UpstreamDirectory = "upstream";

    public static UpstreamManifest Run(string suiteDirectory, string runtimeDirectory, bool updateCommit, TextWriter log)
    {
        UpstreamManifest manifest = UpstreamManifest.Read(suiteDirectory);
        string head = Git(runtimeDirectory, ["rev-parse", "HEAD"]);
        string[] sourceDirectories = manifest.Sources.Select(source => RelativePath(source.From, "from", allowEmpty: true)).Distinct().ToArray();
        string changes = Git(runtimeDirectory, ["status", "--porcelain", "--", .. sourceDirectories.Select(directory => directory.Length == 0 ? "." : directory)]);
        if (changes.Length > 0)
        {
            throw new InvalidOperationException(
                $"The runtime checkout has local changes in the suite's sources, so they would not be {manifest.Commit} as committed:\n{changes}");
        }

        if (!string.Equals(head, manifest.Commit, StringComparison.OrdinalIgnoreCase))
        {
            if (!updateCommit)
            {
                throw new InvalidOperationException(
                    $"The runtime checkout is at {head}, but {UpstreamManifest.FileName} names {manifest.Commit}. " +
                    "Check out that commit, or pass --update to move the suite to the checkout's commit.");
            }

            log.WriteLine($"Moving from {manifest.Commit} to {head}.");
            manifest = manifest with { Commit = head };
            manifest.Write(suiteDirectory);
        }

        var copied = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (UpstreamSource source in manifest.Sources)
        {
            foreach (string file in source.Files)
            {
                string path = RelativePath(file, "files", allowEmpty: false);
                string from = Path.Combine(runtimeDirectory, Combine(source.From, path));
                string relative = Combine(RelativePath(source.To, "to", allowEmpty: true), path);
                if (!File.Exists(from))
                {
                    throw new FileNotFoundException($"{Combine(source.From, file)} is not in the runtime checkout.", from);
                }

                copied[relative] = RewriteNamedCultures(File.ReadAllText(from));
            }
        }

        foreach (UpstreamReplacement replacement in manifest.Replacements)
        {
            if (!copied.TryGetValue(replacement.File, out string? text))
            {
                throw new InvalidDataException($"The replacement for {replacement.File} names a file the suite does not copy.");
            }

            int first = text.IndexOf(replacement.Old, StringComparison.Ordinal);
            if (first < 0 || text.IndexOf(replacement.Old, first + 1, StringComparison.Ordinal) >= 0)
            {
                throw new InvalidDataException(
                    $"The replacement for {replacement.File} must match exactly once ({replacement.Reason}); upstream may have changed the line.");
            }

            copied[replacement.File] = string.Concat(text.AsSpan(0, first), replacement.New, text.AsSpan(first + replacement.Old.Length));
        }

        // Everything is read and checked before the old copy goes, so a sync that fails leaves the suite as it was.
        string target = Path.Combine(suiteDirectory, UpstreamDirectory);
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        foreach ((string relative, string text) in copied)
        {
            string path = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        log.WriteLine($"Copied {copied.Count} files from {manifest.Repository} {manifest.Commit}.");
        return manifest;
    }

    /// <summary>
    /// NetWasm's globalization is invariant, so creating a named culture throws. Upstream builds most of its culture
    /// cases from named cultures inside shared data sources, so rather than lose every case of those sources, each
    /// <c>new CultureInfo(name)</c> and <c>CultureInfo.GetCultureInfo(name)</c> goes through <c>UpstreamCulture.Get</c>,
    /// which returns the invariant culture when the named one can't be created.
    /// </summary>
    internal static string RewriteNamedCultures(string text)
    {
        SyntaxNode root = CSharpSyntaxTree.ParseText(text).GetRoot();
        var targets = root.DescendantNodes().OfType<ExpressionSyntax>().Where(IsNamedCultureCreation).ToList();
        if (targets.Count == 0)
        {
            return text;
        }

        return root.ReplaceNodes(targets, (original, _) =>
        {
            ArgumentListSyntax arguments = original is ObjectCreationExpressionSyntax creation
                ? creation.ArgumentList!
                : ((InvocationExpressionSyntax)original).ArgumentList;
            return SyntaxFactory.InvocationExpression(SyntaxFactory.ParseExpression("UpstreamCulture.Get"), arguments)
                .WithTriviaFrom(original);
        }).ToFullString();
    }

    private static bool IsNamedCultureCreation(ExpressionSyntax expression) => expression switch
    {
        ObjectCreationExpressionSyntax { Type: var type, ArgumentList.Arguments.Count: 1 } =>
            type.ToString() is "CultureInfo" or "System.Globalization.CultureInfo" or "global::System.Globalization.CultureInfo",
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access, ArgumentList.Arguments.Count: 1 } =>
            access.Name.Identifier.Text == "GetCultureInfo" && access.Expression.ToString() is "CultureInfo" or "System.Globalization.CultureInfo",
        _ => false,
    };

    private static string Combine(string directory, string file) =>
        string.IsNullOrEmpty(directory) ? file : directory.TrimEnd('/') + "/" + file;

    /// <summary>
    /// A manifest path names a place inside the runtime checkout or the suite's <c>upstream/</c> directory, so it must be
    /// relative, use '/' and never climb out with "..".
    /// </summary>
    private static string RelativePath(string value, string field, bool allowEmpty)
    {
        if ((value.Length == 0 && allowEmpty)
            || (value.Length > 0 && !Path.IsPathRooted(value) && !value.Contains(':') && !value.Contains('\\')
                && !value.Split('/').Contains("..")))
        {
            return value;
        }

        throw new InvalidDataException($"The manifest's \"{field}\" value \"{value}\" must be a relative path that stays inside its directory.");
    }

    private static string Git(string runtimeDirectory, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo("git", ["-C", runtimeDirectory, .. arguments])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using Process git = Process.Start(start) ?? throw new InvalidOperationException("git could not be started.");
        string output = git.StandardOutput.ReadToEnd().Trim();
        string error = git.StandardError.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0)
        {
            throw new InvalidOperationException($"{runtimeDirectory} is not a git checkout: {error.Trim()}");
        }

        return output;
    }
}
