// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

// The options that name the files of a project's loaded compiler, and those that differ from edit to edit. A request says
// those, and the rest of the command line is the compile the loaded compiler was started for.
internal static class LoadedCompilerOptions
{
    // The file that names the loaded compiler.
    public const string Note = "loadedcompiler";
    // The file the development server keeps while it runs.
    public const string Server = "loadedcompilerserver";
    // The file of one that this build ended before the compile.
    public const string Ended = "loadedcompilerended";
    // Whether the module the last build left may stay.
    public const string LoadPatch = "loadpatch";
    // The edit's own folder, by its name.
    public const string Edit = "edit";
    // A served compile never prints it.
    private const string NoLogo = "nologo";
    // Where the edits have their folders. A build names it too, if it makes edits.
    public const string EditFolder = "editfolder";

    // The files that say what a compile did are written while it runs, even one that ends without an answer.
    private static readonly FrozenSet<string> Diagnostics = new[] { "diagnostictrace", "diagnosticlog" }.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> Names = new[] { Note, Server, Ended, LoadPatch, Edit, NoLogo }.ToFrozenSet(StringComparer.Ordinal);

    public static bool MayServe(NwcArguments arguments) => !arguments.Options.Any(static option => Diagnostics.Contains(option.Name));

    public static ImmutableArray<NwcOption> OfTheCompile(NwcArguments arguments) =>
        [.. arguments.Options.Where(static option => !Names.Contains(option.Name))];

    // Whoever names the file of a loaded compiler names the server's.
    public static string ServerOf(NwcArguments arguments) =>
        arguments.Single(Server) ?? throw CliOptionException.Create($"-{Note} needs -{Server}");

    // The command line of the compile alone.
    public static ImmutableArray<string> CommandLineOfTheCompile(NwcArguments arguments) =>
        [.. OfTheCompile(arguments).Select(static option => option.Spelling), .. arguments.Inputs];

    public static LoadedCompilerRequest RequestOf(NwcArguments arguments)
    {
        return new(LoadedCompilerRequest.CurrentProtocol, LoadedCompilerRequestKind.Compile)
        {
            WholeModule = !arguments.Toggle(LoadPatch),
            Edit = arguments.Single(Edit),
        };
    }

    public static ImmutableArray<string> OfTheRequest(LoadedCompilerRequest request) =>
    [
        .. request.WholeModule ? [] : new[] { $"-{LoadPatch}+" },
        .. request.Edit is { } edit ? new[] { $"-{Edit}:{edit}" } : [],
    ];
}
