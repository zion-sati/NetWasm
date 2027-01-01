// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A method a delegate is made of. A program that takes edits calls one its delegates' functions do not list through the
/// index the delegate holds, with the object it was made for or with none (KeptDelegateTargetEmitter). That call runs no static
/// constructor and passes the object itself, so it serves no method that starts one, and none of a struct.
/// </summary>
internal sealed class DelegateTargetMethodReader(IProgramItemHasher hasher, IMethodInitializationTriggerClassifierFactory triggers) : ICalledMethodReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
    private readonly IMethodInitializationTriggerClassifierFactory _triggers = triggers ?? throw new ArgumentNullException(nameof(triggers));

    public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(metadata);
        var callable = analysis.Instructions.CallableMethods
            .Select(method => (Method: method, Item: _hasher.Hash(ProgramItemKinds.CallableMethods, method.CanonicalName)));
        // Where the code loads the method's address right before it makes a delegate of it. A call through a pointer to a method looks for
        // that in the program's functions.
        var makes = analysis.Instructions.CallSites.Where(site => site.Operation == ManagedCallOperation.Construct && metadata.TypeClassifier.IsDelegateType(site.Target.Definition.DeclaringType))
            .Select(static site => site.Key.InstructionOffset).ToHashSet();
        var instructions = analysis.Body.Body.Instructions;
        var given = instructions.Zip(instructions.Skip(1)).Where(pair => makes.Contains(pair.Second.Offset)).Select(static pair => pair.First.Offset).ToHashSet();
        var loaded = analysis.Instructions.CallSites
            .Where(site => site is { Operation: ManagedCallOperation.LoadFunction, ConstrainedType: null } && given.Contains(site.Key.InstructionOffset))
            .Select(site => (Method: site.Target, Item: _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site))));
        var triggers = _triggers.Create(metadata.Types, metadata.Methods);
        return callable.Concat(loaded).Where(target => (target.Method.Definition.IsStatic || !target.Method.DeclaringType.IsValueType) && !triggers.Classify(target.Method.Definition))
            .Select(static target => new CalledMethod(target.Item, target.Method.Definition, target.Method.IsConstructed ? target.Method : null));
    }
}
