// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Loops;

// What a loop's blocks do that a later instruction could tell: whether none of their instructions has an effect, and the
// types with a static initializer whose static fields they read.
internal sealed record LoopEffectSummary(bool Quiet, IReadOnlySet<(EntityKey Type, CliTypeIdentity? Instantiation)> Owners);

internal interface ILoopEffectSummarizer
{
    LoopEffectSummary Summarize(LoopMethod method, IInstructionEffectClassifier effects, StackDictionary entryStacks, IEnumerable<int> blocks);
}

// The blocks' instructions in order (the body's effect classifier, IInstructionEffectClassifierFactory, which takes its
// calls to effect-free methods and its reads that cannot throw as none), up to the first with an effect, which leaves the
// loop in place; a static field read needs its type initialized first when the type has an initializer.
internal sealed class LoopEffectSummarizer(
    ITypeRepository types,
    IMethodRepository methods,
    IFieldRepository fields) : ILoopEffectSummarizer
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public LoopEffectSummary Summarize(LoopMethod method, IInstructionEffectClassifier effects, StackDictionary entryStacks, IEnumerable<int> blocks)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(entryStacks);
        ArgumentNullException.ThrowIfNull(blocks);
        var owners = new HashSet<(EntityKey Type, CliTypeIdentity? Instantiation)>();
        var instructions = method.Body.Instructions;
        foreach (var block in blocks)
        {
            foreach (var index in method.Indices(block))
            {
                switch (effects.Classify(instructions, entryStacks, index, method.BlockStarts[block]))
                {
                    case InstructionEffect.Observable:
                        return new(false, owners);
                    case InstructionEffect.StaticFieldRead:
                        var owner = StaticFieldInitializationClassifier.Owner(instructions[index], _fields);
                        if (_types.GetTypeDefinition(owner.Type).FindStaticConstructor(_methods) is not null)
                        {
                            owners.Add(owner.InitializationKey);
                        }
                        break;
                }
            }
        }
        return new(true, owners);
    }
}
