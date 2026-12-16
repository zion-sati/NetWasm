// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

internal sealed record LinkedCorpusReceiptEnvironment(string? Directory);

internal interface ILinkedCorpusReceiptDestinationValidator
{
    string Validate(string compilationDirectory);
}

// Filesystem adapter: validates the durable destination before expensive linked execution.
internal sealed class LinkedCorpusReceiptDestinationValidator(
    LinkedCorpusReceiptEnvironment environment) : ILinkedCorpusReceiptDestinationValidator
{
    public string Validate(string compilationDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(compilationDirectory);
        var destination = environment.Directory;
        if (string.IsNullOrWhiteSpace(destination) || !Path.IsPathFullyQualified(destination))
            throw new InvalidOperationException("NETWASM_CORPUS_RECEIPTS must be an absolute existing directory.");
        var root = new DirectoryInfo(destination);
        if (!root.Exists)
            throw new DirectoryNotFoundException("The linked receipt directory must already exist.");
        // Resolve directory links, including macOS /tmp, before checking ownership.
        var resolvedRoot = Resolve(root);
        var runRoot = Resolve(new DirectoryInfo(compilationDirectory).Parent!);
        var relative = Path.GetRelativePath(runRoot, resolvedRoot);
        if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            throw new ArgumentException("Linked receipts must be outside the disposable corpus root.");

        // Permission bits alone do not account for ACLs or read-only mounts. Create a
        // unique, automatically removed probe without touching existing evidence.
        var probe = Path.Combine(resolvedRoot, ".netwasm-receipt-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            stream.WriteByte(0);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                "NETWASM_CORPUS_RECEIPTS must allow creating and writing receipt files.", failure);
        }
        return resolvedRoot;
    }

    private static string Resolve(DirectoryInfo directory)
    {
        // A root is never a link, and Windows does not open a drive root as one: ResolveLinkTarget throws
        // DirectoryNotFoundException for C:\.
        if (directory.Parent is not { } parent) return directory.FullName;
        // A volume mounted in a folder is a link whose final target is that folder itself: following it would
        // never end, and the folder's own path is already the resolved one.
        var target = directory.ResolveLinkTarget(returnFinalTarget: true);
        if (target is not null && !SamePath(target.FullName, directory.FullName))
            return Resolve(new DirectoryInfo(target.FullName));
        return Path.Combine(Resolve(parent), directory.Name);
    }

    private static bool SamePath(string left, string right) => string.Equals(
        Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right),
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
