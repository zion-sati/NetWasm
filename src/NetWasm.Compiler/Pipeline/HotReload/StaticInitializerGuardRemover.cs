// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A class can have had a static constructor before, which an edit took away once it had run. The one it gets now has the same token
// and has not run: it needs a mark of its own, for each instantiation of a generic class too, and a function that checks that one. The
// program calls the old function, which no patch can replace.
internal sealed class StaticInitializerGuardRemover(IFirstStaticConstructorReader constructors) : IStaticInitializerGuardRemover
{
    private static readonly string Check = StaticInitializerGuard.SymbolFor("");

    private readonly IFirstStaticConstructorReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));

    public ProgramNumbers Remove(ProgramNumbers numbers, CompilationInputObservation inputs, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(metadata);
        var given = _constructors.Read(inputs, metadata);
        return given.IsEmpty ? numbers : numbers with
        {
            StaticData = numbers.StaticData.RemoveRange(numbers.StaticData.Keys.Where(place => place.Kind == StaticDataKind.StaticInitializerGuard &&
                given.Any(constructor => IsOf(place.Name, constructor.Key)))),
            Functions = numbers.Functions.RemoveRange(numbers.Functions.Keys.Where(function => function.StartsWith(Check, StringComparison.Ordinal) &&
                given.Any(constructor => IsOf(function[Check.Length..], constructor.Key)))),
        };
    }

    private static bool IsOf(string name, EntityKey constructor) => name == StaticInitializerGuard.KeyFor(constructor) ||
        (name.StartsWith($"[{constructor.Assembly.Name}]", StringComparison.Ordinal) && name.EndsWith($"::0x{constructor.MetadataToken:x8}", StringComparison.Ordinal));
}
