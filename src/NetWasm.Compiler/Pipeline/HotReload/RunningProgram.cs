// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The program an edit takes the place of: its module and which build that is, the numbers it knows its parts by, how its
/// types and static data are laid out, the functions its module calls through its table, and the types it may have instances
/// and Type objects of.
/// </summary>
internal sealed record RunningProgram(byte[] Module, string Id, ProgramNumbers Numbers, UnitKeptLayouts Layouts, ImmutableArray<int> SlottedFunctions)
{
    // What the runtime it is linked with can do.
    public ImmutableArray<string> RuntimeFeatures { get; init; } = [];
    public ImmutableArray<CliTypeIdentity> AllocatedTypes { get; init; } = [];
    public ImmutableArray<CliTypeIdentity> RuntimeTypes { get; init; } = [];

    // The build of the whole module there is, if any may stay (CompilerOptions.HotReloadBase).
    public string? WholeModule { get; init; }

    // What differs in its module from the base; none where it is the base.
    public BaseModuleChanges? BaseChanges { get; init; }

    // The types its file of type names has.
    public ImmutableHashSet<int> NamedTypes { get; init; } = [];

    // The modules the app was given for JSHost.ImportAsync.
    public ImmutableArray<HostInteropModuleImport> ModuleImports { get; init; } = [];

    // The static constructors that edits gave its classes, with those of this one.
    public ImmutableArray<GivenStaticConstructor> StaticConstructors { get; init; } = [];

    // The methods its delegates may call.
    public ImmutableArray<MethodInstanceModel> CallableMethods { get; init; } = [];
}
