// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.FastEdits.Projects;

/// <summary>
/// Evaluates the project in a process of its own. MSBuild and what it loads for an SDK would stay in this one for good, beside generators
/// that must not find them.
/// </summary>
internal sealed class ProjectItemReader : IProjectItemReader
{
    private const string Sources = "Compile";
    // What the notes of a build take for files that an edit cannot change.
    private static readonly ImmutableArray<string> Others = ["Content", "None", "EmbeddedResource", "AdditionalFiles", "AvaloniaResource", "AvaloniaXaml"];

    public async Task<ProjectItems> ReadAsync(ProjectEvaluation project, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);
        using var process = Process.Start(StartOf(project))!;
        try
        {
            // It would wait for a reader once a pipe is full.
            var errors = process.StandardError.ReadToEndAsync(cancellationToken);
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            // It prints its errors where the answer would be.
            if (process.ExitCode != 0) throw new BuildNeededException($"MSBuild did not evaluate {project.Project}. {output}{await errors.ConfigureAwait(false)}".TrimEnd());
            return Read(output, project);
        }
        catch (OperationCanceledException)
        {
            process.Kill();
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static ProcessStartInfo StartOf(ProjectEvaluation project)
    {
        var start = new ProcessStartInfo(project.DotNet, [Path.Combine(project.BuildFolder, "MSBuild.dll"), project.Project, "-nologo", "-noAutoResponse",
            $"-getItem:{string.Join(',', Others.Prepend(Sources))}", .. project.Properties.Select(static property => $"-p:{property.Key}=\"{property.Value}\"")])
        {
            WorkingDirectory = Path.GetDirectoryName(project.Project),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        // A server of MSBuild would stay.
        start.Environment["MSBUILDUSESERVER"] = "0";
        return start;
    }

    private static ProjectItems Read(string output, ProjectEvaluation project)
    {
        try
        {
            using var document = JsonDocument.Parse(output);
            var items = document.RootElement.GetProperty("Items");
            return new([.. Values(items, Sources, "Identity")], Others.SelectMany(type => Values(items, type, "FullPath")).ToHashSet(StringComparer.Ordinal));
        }
        catch (Exception failure) when (failure is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new BuildNeededException($"MSBuild did not say what belongs to {project.Project}. {failure.Message}");
        }
    }

    private static List<string> Values(JsonElement items, string type, string name) => items.GetProperty(type).EnumerateArray().Select(item => item.GetProperty(name).GetString()!).ToList();
}
