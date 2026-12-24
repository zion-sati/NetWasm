// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A known-argument copy's body with its fixed values applied (KnownArgumentCallSpecializer makes the copies): a virtual
// call on an object of a known class calls the class's implementation directly, with no null check since the object is
// not null, and a null test or comparison with null of a fixed argument becomes its answer, which constant branch
// folding then takes, as an isinst or cast its class decides becomes its value or null. A call of a known delegate's
// Invoke calls the delegate's method directly (KnownDelegateCallResolver),
// with the delegate's target loaded from it first when the method reads it, unboxed for a value type's method, and null when
// the method takes a target it never reads. The facts hold at every call that reaches
// the copy, so the copy behaves as the method does for every argument the facts allow. Each use takes the value its load
// reads (KnownArgumentValueReader): the copy's for the argument on entry, or what the stores that reach it store, which
// must be one value. An argument whose address the body takes is left as it is.
//
// The chain runs it twice. Before folding, `p ??= X` joins the entry value and X at every later load, so only the test
// is known; the fold then drops the store or the path around it, and the second run takes the loads after it.
internal sealed class KnownArgumentBodyRewriter(
    IKnownValueBodyAnalyzer analyzer,
    IKnownArgumentValueReader values,
    IKnownArgumentUseFinder uses,
    IDispatchTargetResolver dispatchTargets,
    IKnownDelegateCallResolver delegateCalls,
    ITypeTestDecider typeTests) : IMethodRewriteRule
{
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IKnownArgumentUseFinder _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));
    private readonly ITypeTestDecider _typeTests = typeTests ?? throw new ArgumentNullException(nameof(typeTests));
    private readonly IKnownDelegateCallResolver _delegateCalls = delegateCalls ?? throw new ArgumentNullException(nameof(delegateCalls));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.MethodInstance?.KnownArguments is not { } known)
        {
            return body;
        }

        // A constant is no object: KnownConstantArgumentRewriter applies it. What may be null is only its class, which the
        // type rules read (ICopyArgumentTypeReader).
        var objects = known.Arguments.Where(static argument => argument.Value is not (KnownInt32 or KnownObjectOrNull)).ToArray();
        if (objects.Length == 0)
        {
            return body;
        }
        var analyzed = _analyzer.Analyze(body, objects.Select(static argument => argument.Index));
        var rewritten = body.Instructions.ToBuilder();
        // The instruction each load of a delegate's target goes after: the load of the argument that holds the delegate.
        Dictionary<int, CilInstruction[]>? targets = null;
        var changed = false;
        foreach (var (argument, _) in objects)
        {
            var found = _uses.Find(body, analyzed.Validated, analyzed.Origins, argument);
            foreach (var use in found.IsDefault ? [] : found)
            {
                // Known answers say what a type test of an object gives, and nothing else: the value may be null.
                if (_values.Read(analyzed, use.Load) is not { } value ||
                    value is KnownTypeAnswers && use.Kind is not (KnownArgumentUseKind.TypeTest or KnownArgumentUseKind.Cast))
                {
                    continue;
                }
                var isNull = value is KnownNull;
                switch (use.Kind)
                {
                    case KnownArgumentUseKind.NullTest:
                        rewritten[use.Load] = Constant(body.Instructions[use.Load], isNull ? 0 : 1);
                        break;
                    case KnownArgumentUseKind.NullComparison:
                        // ceq answers whether the argument is null; cgt.un with the argument first, whether it is not.
                        var equal = body.Instructions[use.Reader].Operation == CilOperation.CompareEqual;
                        rewritten[use.Load] = Nop(body.Instructions[use.Load]);
                        rewritten[use.Null] = Nop(body.Instructions[use.Null]);
                        rewritten[use.Reader] = Constant(body.Instructions[use.Reader], isNull == equal ? 1 : 0);
                        break;
                    case KnownArgumentUseKind.NullBranch:
                        // beq is taken when the argument is null, bne.un when it is not.
                        var taken = body.Instructions[use.Reader].Operation == CilOperation.BranchIfEqual;
                        rewritten[Math.Min(use.Load, use.Null)] = Nop(body.Instructions[Math.Min(use.Load, use.Null)]);
                        rewritten[Math.Max(use.Load, use.Null)] =
                            Constant(body.Instructions[Math.Max(use.Load, use.Null)], isNull == taken ? 1 : 0);
                        rewritten[use.Reader] = body.Instructions[use.Reader] with { Operation = CilOperation.BranchIfTrue };
                        break;
                    case KnownArgumentUseKind.TypeTest or KnownArgumentUseKind.Cast when isNull ||
                        use.Kind == KnownArgumentUseKind.TypeTest && Decided(value, use) == TypeTestAnswer.Never:
                        // Null passes a test and a cast as null, and an object of another class a test.
                        rewritten[use.Load] = Null(body.Instructions[use.Load]);
                        rewritten[use.Reader] = Nop(body.Instructions[use.Reader]);
                        break;
                    case KnownArgumentUseKind.TypeTest or KnownArgumentUseKind.Cast when Decided(value, use) == TypeTestAnswer.Always:
                        rewritten[use.Reader] = Nop(body.Instructions[use.Reader]);
                        break;
                    case KnownArgumentUseKind.Receiver when value is KnownDelegateObject bound &&
                        _delegateCalls.Resolve(bound, use.Callee!) is { } direct:
                        if (!direct.ReadsTarget)
                        {
                            rewritten[use.Load] = Null(body.Instructions[use.Load]);
                        }
                        else if (direct.Target is { } target)
                        {
                            var load = body.Instructions[use.Load] with
                            {
                                Operation = CilOperation.LoadField,
                                Operand = new CilOperand.Entity(target),
                            };
                            (targets ??= [])[use.Load] = direct.Unboxed is { } type
                                ? [load, load with { Operation = CilOperation.Unbox, Operand = new CilOperand.TypeIdentity(type) }]
                                : [load];
                        }
                        else
                        {
                            rewritten[use.Load] = Nop(body.Instructions[use.Load]);
                        }
                        rewritten[use.Reader] = body.Instructions[use.Reader] with
                        {
                            Operation = CilOperation.Call,
                            Operand = new CilOperand.MethodInstance(direct.Method),
                        };
                        break;
                    case KnownArgumentUseKind.Receiver when value.ExactType is { } exact &&
                        _dispatchTargets.Resolve(use.Callee!, exact)?.Method is { Definition.HasManagedBody: true } implementation:
                        rewritten[use.Reader] = body.Instructions[use.Reader] with
                        {
                            Operation = CilOperation.Call,
                            Operand = new CilOperand.MethodInstance(implementation),
                        };
                        break;
                    default:
                        continue;
                }
                changed = true;
            }
        }
        if (!changed)
        {
            return body;
        }
        var applied = body with { Instructions = rewritten.ToImmutable() };
        return targets is null
            ? applied
            : RenumberedInstructions.Splice(applied, [.. applied.Instructions.Select((instruction, index) =>
                targets.TryGetValue(index, out var loads) ? [instruction, .. loads] : new List<CilInstruction> { instruction })]);
    }

    private TypeTestAnswer Decided(KnownValue value, KnownArgumentUse use) => value switch
    {
        { ExactType: { } exact } => _typeTests.Decide(new(exact, IsExact: true), use.Tested!),
        KnownTypeAnswers answers when answers.AnswerOf(use.Tested!) is { } passes =>
            passes ? TypeTestAnswer.Always : TypeTestAnswer.Never,
        _ => TypeTestAnswer.Unknown,
    };

    private static CilInstruction Null(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.LoadNull, Operand = new CilOperand.None() };

    private static CilInstruction Constant(CilInstruction instruction, int value) =>
        instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(value) };

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
