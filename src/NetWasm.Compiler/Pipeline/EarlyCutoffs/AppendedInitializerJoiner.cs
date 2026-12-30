// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedInitializerJoiner : IAppendedInitializerJoiner
{
    public UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedInitializer> initializers)
    {
        ArgumentNullException.ThrowIfNull(plans);
        if (initializers.IsEmpty) return plans;
        var data = plans.Target.ModuleData;
        // An edit adds none to a program without any (AppendedInitializerPlacer).
        var functions = data.StaticInitializerFunctions!;
        return plans with
        {
            Layouts = new(new ExtendedDictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>(plans.Layouts.Answers,
                initializers.SelectMany(Answers).ToImmutableDictionary(static answer => (answer.Kind, answer.Key), static answer => (ReadOnlyMemory<byte>)answer.Answer))),
            Target = plans.Target with
            {
                ModuleData = data with
                {
                    StaticInitializerFunctions = functions with
                    {
                        Initializers = [.. functions.Initializers, .. initializers.Select(static added =>
                            new StaticInitializerFunction(added.GuardKey, added.Function, added.ConstructorFunction, added.Guard))],
                    },
                },
            },
        };
    }

    // Code that uses the type may run the constructor, which may collect. No unit of the last compile asked about it.
    private static AppendedLayout[] Answers(AppendedInitializer added)
    {
        var (definition, constructed) = added.Constructor;
        return
        [
            AppendedLayout.Of(UnitQueryKind.StaticInitializerGuard, added.GuardKey,
                new UnitLookup<StaticInitializerGuard>(true, new(added.Guard, constructed is null ? definition : null, constructed))),
            constructed is null
                ? AppendedLayout.Of(UnitQueryKind.AllocatingMethod, UnitQueryKeys.Of(definition), true)
                : AppendedLayout.Of(UnitQueryKind.AllocatingConstructedMethod, constructed, true),
        ];
    }
}
