// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A string's constructors have no bodies. As CoreCLR, NativeAOT and Mono do, a newobj
// of one calls string's static Ctor method of the same parameters instead, which
// validates the arguments and fills a string from FastAllocateString. Both leave the
// new string where the arguments were.
internal sealed class StringConstructorRewriter(
    ICalledMethodResolver calledMethods,
    IStringCreationMethodResolver creations,
    ISymbolFormatter symbols) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IStringCreationMethodResolver _creations = creations ?? throw new ArgumentNullException(nameof(creations));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        ImmutableArray<CilInstruction>.Builder? rewritten = null;
        var instructions = body.Instructions;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operation != CilOperation.NewObject ||
                _calledMethods.Resolve(instruction)?.Definition is not { } constructor ||
                _symbols.Format(constructor.DeclaringType) != "System.String")
            {
                continue;
            }
            rewritten ??= instructions.ToBuilder();
            rewritten[index] = instruction with
            {
                Operation = CilOperation.Call,
                Operand = new CilOperand.MethodInstance(_creations.Resolve(constructor, instruction.Offset)),
            };
        }
        return rewritten is null ? body : body with { Instructions = rewritten.ToImmutable() };
    }

    // The call a newobj of a string constructor becomes, which allocates the string as the newobj did.
    public static bool IsConstructorCall(MethodInstanceModel? method) =>
        method is { DeclaringType.CanonicalName: "primitive:string", Definition: { Name: "Ctor", IsStatic: true } };
}
