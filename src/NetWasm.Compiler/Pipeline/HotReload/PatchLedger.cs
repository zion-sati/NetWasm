// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// What the edits since a hot-reload build's last full compile added to it, and the static data left for more: the next
/// free address and the end of the room (PatchReserve), what a string object's header holds, and the function indices free
/// for more, whose slots the running program's table has. An edit reads what earlier ones added, since the running program
/// keeps it. A ledger that lacks an entry, as an older compiler's may, is not read: it does not say that there is none.
/// </summary>
internal sealed record PatchLedger(
    [property: JsonRequired] int NextAddress,
    [property: JsonRequired] int EndAddress,
    [property: JsonRequired] int StringTypeId,
    [property: JsonRequired] int NextFunction,
    [property: JsonRequired] int EndFunction)
{
    [JsonRequired]
    public ImmutableArray<AppendedString> Strings { get; init; } = [];

    // The catch clause tables of the exception groups edits added.
    [JsonRequired]
    public ImmutableArray<AppendedClauseTable> ClauseTables { get; init; } = [];

    // The exception filters of the methods edits wrote, as a full compile names them.
    [JsonRequired]
    public ImmutableArray<AppendedFilter> Filters { get; init; } = [];

    // The types edits added.
    [JsonRequired]
    public ImmutableArray<AppendedType> Types { get; init; } = [];

    // The types of the last full compile's program that edits were the first to make objects of.
    [JsonRequired]
    public ImmutableArray<MadeType> MadeTypes { get; init; } = [];

    // The program's enums, where an edit added or changed one; null before the first.
    [JsonRequired]
    public AppendedLayout? Enums { get; init; }

    // The static constructors of the types edits added or were the first to use.
    [JsonRequired]
    public ImmutableArray<AppendedInitializer> Initializers { get; init; } = [];

    // The static fields edits were the first to name.
    [JsonRequired]
    public ImmutableArray<AppendedStaticField> StaticFields { get; init; } = [];

    // The methods edits were the first to make a delegate of.
    [JsonRequired]
    public ImmutableArray<UnitMethodInstance> DelegateTargets { get; init; } = [];

    // The types of delegates that edits were the first to call one of.
    [JsonRequired]
    public ImmutableArray<AppendedDelegate> Delegates { get; init; } = [];

    // The functions edits added, in index order.
    [JsonRequired]
    public ImmutableArray<AppendedFunction> Functions { get; init; } = [];

    // The shared dispatch functions edits added, each in the same range.
    [JsonRequired]
    public ImmutableArray<AppendedDispatch> Dispatches { get; init; } = [];

    // The static constructors that edits gave classes the program had.
    [JsonRequired]
    public ImmutableArray<GivenStaticConstructor> StaticConstructors { get; init; } = [];

    // The methods whose code edits read for a caller and which had no function then (UnitProgramFacts.ReadMethods).
    [JsonRequired]
    public ImmutableArray<EntityKey> ReadMethods { get; init; } = [];

    // The members that code of edits looks up by name (UnitProgramFacts.AskedMembers has the last full compile's).
    [JsonRequired]
    public ImmutableArray<AskedMember> AskedMembers { get; init; } = [];

    // The methods edits wrote whose code has cases for types, where no list of the last full compile's has them.
    [JsonRequired]
    public ImmutableArray<UnitTypeCases> TypeCases { get; init; } = [];

    // The stack-trace symbols of the methods edits wrote; none before the first edit of a build with stack traces.
    [JsonRequired]
    public PatchSymbolLedger? Symbols { get; init; }
}

/// <summary>A literal an edit added, as UTF-16 code units: one may be half of a surrogate pair, which JSON does not hold.</summary>
internal sealed record AppendedString(ImmutableArray<ushort> CodeUnits, int Address);

/// <summary>What the runtime reads of the clauses of an exception group an edit added (ExceptionClauseTable), and where it is.</summary>
internal sealed record AppendedClauseTable(ImmutableArray<int> Numbers, int Address);

/// <summary>An exception filter an edit added, by its name (FilterNamer), and the number that exception tables have for it.</summary>
internal sealed record AppendedFilter(string Name, int Number);

/// <summary>A static field an edit gave storage, for a field of an instantiation its name with the type arguments, and the addresses of the references in it, which the collector reads.</summary>
internal sealed record AppendedStaticField(EntityKey Field, string? Constructed, int Address, int Size, ImmutableArray<int> Roots);

/// <summary>A type that the program had and made no object of before an edit did.</summary>
internal sealed record MadeType([property: JsonRequired, JsonConverter(typeof(TypeIdentityJsonConverter))] CliTypeIdentity Identity);
