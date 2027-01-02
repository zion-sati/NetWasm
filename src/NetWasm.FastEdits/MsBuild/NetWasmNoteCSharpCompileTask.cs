// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Build.Framework;
using NetWasm.FastEdits.Builds;
using NetWasm.FastEdits.Hosting;
using MsBuildTask = Microsoft.Build.Utilities.Task;

namespace NetWasm.FastEdits.MsBuild;

/// <summary>Notes how the C# compiler ran, for the edits after this build and after later ones that have nothing to compile. Whatever goes wrong here costs only the fast edits.</summary>
public sealed class NetWasmNoteCSharpCompileTask : MsBuildTask
{
    [Required]
    public string NotePath { get; set; } = "";

    [Required]
    public ITaskItem[] Arguments { get; set; } = [];

    /// <summary>The ticks of the UTC time at which the C# compiler started.</summary>
    [Required]
    public string Started { get; set; } = "";

    [Required]
    public string Assembly { get; set; } = "";

    /// <summary>The digest of the assembly, if another step has changed it since.</summary>
    public string? Digest { get; set; }

    /// <summary>Why there is no note, or empty.</summary>
    [Output]
    public string Failure { get; private set; } = "";

    public override bool Execute()
    {
        try
        {
            // It is of another assembly.
            File.Delete(NotePath);
            // MSBuild writes a digest with upper case digits, whoever reads the note with lower case ones.
            var digest = Digest is { Length: > 0 } ? Digest.ToLowerInvariant() : Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Assembly)));
            var note = new CSharpNote([.. Arguments.Select(static argument => argument.ItemSpec)], digest, new(long.Parse(Started, CultureInfo.InvariantCulture), DateTimeKind.Utc));
            OwnFileReplacer.Replace(NotePath, JsonSerializer.SerializeToUtf8Bytes(note, SessionNoteJsonContext.Default.CSharpNote));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            Failure = failure.Message;
        }
        return true;
    }
}
