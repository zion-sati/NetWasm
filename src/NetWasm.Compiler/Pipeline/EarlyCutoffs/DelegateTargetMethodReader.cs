// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A method a delegate is made of. A program that takes edits calls one its delegates' functions do not list through the
/// index the delegate holds, with the object it was made for (KeptDelegateTargetEmitter). That call runs no static
/// constructor and passes the object itself, so it serves the instance methods of a reference type, as every lambda is.
/// </summary>
internal sealed class DelegateTargetMethodReader(IProgramItemHasher hasher) : ICalledMethodReader
{
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public IEnumerable<CalledMethod> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, IMethodRepository methods)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(methods);
        var callable = analysis.Instructions.CallableMethods
            .Select(method => (Method: method, Item: _hasher.Hash(ProgramItemKinds.CallableMethods, method.CanonicalName)));
        // Where the code loads the method's address, for the delegate it makes.
        var loaded = analysis.Instructions.CallSites.Where(static site => site is { Operation: ManagedCallOperation.LoadFunction, ConstrainedType: null })
            .Select(site => (Method: site.Target, Item: _hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site))));
        return callable.Concat(loaded).Where(static target => !target.Method.Definition.IsStatic && !target.Method.DeclaringType.IsValueType)
            .Select(static target => new CalledMethod(target.Item, target.Method.Definition, target.Method.IsConstructed ? target.Method : null));
    }
}
