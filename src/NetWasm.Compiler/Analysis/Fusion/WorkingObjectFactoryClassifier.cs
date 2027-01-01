// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A method that makes objects whose constructors work, as OrderBy does, and always returns a new one: one that may return an
// object it made before, as a cache does, would take the caller's code twice for an object it seldom makes. The answer depends
// only on the method and the compile's metadata, so it is kept for the compile.
internal sealed class WorkingObjectFactoryClassifier(
    IObjectFactoryClassifier others,
    ICalleeMethodBodyReader bodies,
    IMethodSpecializer specializer,
    INonFallthroughEntryFinder entries,
    IWorkingConstructorReader constructors) : IObjectFactoryClassifier
{
    private readonly IObjectFactoryClassifier _others = others ?? throw new ArgumentNullException(nameof(others));
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IWorkingConstructorReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly ConcurrentDictionary<string, bool> _answers = new();

    public bool Makes(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _others.Makes(method) || method.Signature.ReturnType == CliValueKind.ManagedReference && method.Definition.HasManagedBody &&
            _answers.GetOrAdd(method.CanonicalName, _ => Read(method));
    }

    private bool Read(MethodInstanceModel method)
    {
        if (!_bodies.TryReadMethodBody(method, out var body) ||
            !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject))
        {
            return false;
        }

        var specialized = _specializer.Rewrite(body);
        var entered = _entries.Find(specialized);
        CilInstruction? last = null;
        // The value just put in a local, which the return reads right after it: a choice of two things leaves one so once it is decided.
        (int Local, CilInstruction Value)? stored = null;
        var makes = false;
        foreach (var instruction in specialized.Instructions)
        {
            // What a branch brings here is another value: cached ?? new Item().
            if (entered.Contains(instruction.Offset))
            {
                last = null;
                stored = null;
            }

            if (instruction.Operation == CilOperation.Nop) continue;
            if (instruction.Operation == CilOperation.Return)
            {
                if (last is null || _constructors.Read(last) is null) return false;
                makes = true;
            }

            var value = instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index read } && stored is { } put && put.Local == read.Value
                ? put.Value
                : instruction;
            stored = instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } && last is not null ? (local.Value, last) : null;
            last = value;
        }

        return makes;
    }
}
