// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion;

// On any of its paths: which one a call takes is known only in the caller. The object may keep arguments first, as an iterator
// does its method's, and may be what a returned delegate is over, as a lambda's captured values are. The answer depends only
// on the method and the compile's metadata, so it is kept for the compile.
internal sealed class ObjectFactoryClassifier(
    ICalleeMethodBodyReader bodies,
    IMethodSpecializer specializer,
    IReplaceableConstructionReader constructions,
    IFilledObjectFinder filled) : IObjectFactoryClassifier
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly IReplaceableConstructionReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly IFilledObjectFinder _filled = filled ?? throw new ArgumentNullException(nameof(filled));
    private readonly ConcurrentDictionary<string, bool> _answers = new();

    public bool Makes(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Signature.ReturnType != CliValueKind.ManagedReference || !method.Definition.HasManagedBody) return false;
        return _answers.GetOrAdd(method.CanonicalName, _ => Read(method));
    }

    private bool Read(MethodInstanceModel method)
    {
        if (!_bodies.TryReadMethodBody(method, out var body) ||
            !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.NewObject))
        {
            return false;
        }

        var instructions = _specializer.Rewrite(body).Instructions
            .Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        return Enumerable.Range(1, instructions.Length - 1).Any(index =>
            instructions[index].Operation == CilOperation.Return && _constructions.Read(instructions[_filled.Find(instructions, index - 1)]) is not null);
    }
}
