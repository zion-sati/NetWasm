// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Splitting;

internal interface ISplitCallMatcher
{
    // A LoadAsync call's piece name and lambda, as C# writes `LoadAsync("name", () => ...)`: the name's ldstr, the
    // lambda's closure (none, a closure object, or the guard of C#'s cache of the delegate in a static field or in a
    // closure's field), its ldftn and the delegate's newobj (and the cache store) before the call. A forwarder's call
    // ([LazyLoadForwarder]) has `trailing` arguments after the body, which are skipped first. A call whose body is not a
    // delegate made at the call, after a name that is not a constant, hands on a body it holds (a library passing on
    // what a forwarder took, maybe through a call or a store of its own): no piece and no reason, so nothing to report.
    // A delegate made at the call that is not split always says why. The work is the length of the call's arguments:
    // `branches` answers each range check in the range's length.
    (string? Piece, EntityKey Lambda, string? Reason) Match(
        ImmutableArray<CilInstruction> instructions, IIncomingBranches branches, int call,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods, Func<CilOperand, string?> fieldName,
        int trailing = 0);
}

/// <summary>Reads a split call's piece name and lambda back from the IL that computes its arguments.</summary>
internal sealed class SplitCallMatcher : ISplitCallMatcher
{
    public (string? Piece, EntityKey Lambda, string? Reason) Match(
        ImmutableArray<CilInstruction> instructions, IIncomingBranches branches, int call,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods, Func<CilOperand, string?> fieldName,
        int trailing = 0)
    {
        var end = RuntimeAsyncCallStart(instructions, call - 1, methods);
        if (BeforeArguments(instructions, branches, end, trailing, methods) is not { } bodyEnd)
            return (null, default, "an argument after its body is not a simple value (use a local for it).");
        var at = bodyEnd;
        var constructed = 0;
        var stored = false;
        int? fieldStore = null;
        while (at >= 0)
        {
            if (instructions[at].Operation is CilOperation.NewObject or CilOperation.Duplicate or
                CilOperation.StoreStaticField or CilOperation.Nop)
            {
                // A store into a field other than C#'s cache of a static lambda (<>9__0_0) keeps the delegate where the
                // program can call it without LoadAsync, before the piece loads (`LoadAsync("p", s_saved = () => ...)`).
                if (instructions[at].Operation == CilOperation.StoreStaticField && !IsCacheField(fieldName, at, instructions))
                    stored = true;
                if (instructions[at].Operation == CilOperation.NewObject) constructed++;
                at--;
            }
            else if (constructed == 0 && fieldStore is null && SpilledIntoField(instructions, at))
            {
                // The delegate goes into an object's field through a local, and the local is the argument: C#'s cache
                // of a lambda in a closure's field, or a store of the program's own (read below, once the ldftn is
                // known). Next is the delegate's dup.
                fieldStore = at - 1;
                at -= 3;
            }
            else
            {
                break;
            }
        }
        // No delegate is made at the end of the body: a library hands on a body it holds, unless the name is a constant
        // (a call meant to split). A field store takes the field's object before the stored value.
        if (constructed == 0 && HandsOn(instructions, branches, at, fieldStore is null ? 1 : 2, methods))
            return (null, default, null);
        if (at < 0 || instructions[at].Operation != CilOperation.LoadFunction || constructed != 1)
            return (null, default, "its body is not a delegate made at the call.");
        int? cachedStart = null;
        if (fieldStore is { } store)
        {
            if (IsCacheField(fieldName, store, instructions) && ClosureCacheStart(instructions, at, store) is { } start)
                cachedStart = start;
            else
                stored = true;
        }
        if (instructions[at].Operand.CalledMethod() is not { } lambda || !methods.TryGetValue(lambda, out var target) ||
            !IsLambda(target.Name))
        {
            return (null, default, "its body is not a lambda (a method group or local function can run elsewhere too).");
        }
        if (stored) return (null, default, "its body's delegate is also stored in a field, so it can run without the piece.");
        // The piece name is the whole argument right before the body: one ldstr. A branch from outside into the code
        // between it and the call can bring another name (a conditional's other arm).
        if ((cachedStart ?? BodyStart(instructions, branches, at, methods)) is not { } bodyStart ||
            LoadedString(instructions, bodyStart - 1) is not { } piece ||
            branches.EnteredFromOutside(bodyStart - 1, call))
        {
            return (null, default, "its piece name is not a constant string.");
        }
        return IsPieceName(piece)
            ? (piece, lambda, null)
            : (null, default, $"its piece name '{piece}' is not 1 to 64 lowercase letters, digits and hyphens " +
                "starting with a letter or digit.");
    }

    // The string an ldstr at `at` loads, or null when no ldstr is there.
    private static string? LoadedString(ImmutableArray<CilInstruction> instructions, int at) =>
        at >= 0 && instructions[at].Operation == CilOperation.LoadString &&
        instructions[at].Operand is CilOperand.UserString { Value: var value }
            ? value
            : null;

    // Whether the field the instruction at `at` names is one of C#'s delegate caches (<>9__0_0 for a static lambda,
    // <>9__1 in a closure).
    private static bool IsCacheField(Func<CilOperand, string?> fieldName, int at, ImmutableArray<CilInstruction> instructions) =>
        fieldName(instructions[at].Operand)?.StartsWith("<>9__", StringComparison.Ordinal) == true;

    // `dup; stloc t; stfld F; ldloc t` ending at `at`: a delegate stored into an object's field through a local that
    // is then the argument.
    private static bool SpilledIntoField(ImmutableArray<CilInstruction> instructions, int at) =>
        at >= 3 &&
        instructions[at].Operation == CilOperation.LoadLocal &&
        instructions[at - 1].Operation == CilOperation.StoreField &&
        instructions[at - 2].Operation == CilOperation.StoreLocal &&
        instructions[at - 2].Operand == instructions[at].Operand &&
        instructions[at - 3].Operation == CilOperation.Duplicate;

    // The first instruction of C#'s cache of a lambda in a closure's field, which it writes where the lambda is made in
    // a nested lambda or a loop that can run more than once while the closure lives, for the ldftn at `loadFunction` and
    // the cache's stfld at `store`: `c; ldfld <>9__N; dup; brtrue next; pop; c; c; ldftn; newobj; dup; stloc t;
    // stfld <>9__N; ldloc t`, where `c` is the closure (an argument or a local, then the fields that lead to it) each
    // time and `next` follows the ldloc. Null when the code is not that.
    private static int? ClosureCacheStart(ImmutableArray<CilInstruction> instructions, int loadFunction, int store)
    {
        // The call follows the ldloc, so `next` is always there.
        if (loadFunction != store - 4 ||
            ClosureStart(instructions, loadFunction - 1) is not { } target ||
            ClosureStart(instructions, target - 1) is not { } owner ||
            !SameCode(instructions, owner, target, target, loadFunction))
        {
            return null;
        }
        var guard = owner - 5;
        if (guard < 0 ||
            instructions[owner - 1].Operation != CilOperation.Pop ||
            instructions[owner - 2].Operation != CilOperation.BranchIfTrue ||
            instructions[owner - 2].Operand is not CilOperand.BranchTarget { Offset: var next } ||
            next != instructions[store + 2].Offset ||
            instructions[owner - 3].Operation != CilOperation.Duplicate ||
            instructions[owner - 4].Operation != CilOperation.LoadField ||
            instructions[owner - 4].Operand != instructions[store].Operand ||
            ClosureStart(instructions, guard) is not { } start ||
            !SameCode(instructions, start, guard + 1, target, loadFunction))
        {
            return null;
        }
        return start;
    }

    // The first instruction of a closure value that ends at `end`: an argument or a local, then any instance fields
    // read from it (a nested closure's link to its parent, CS$<>8__locals1). Null when the code is not that.
    private static int? ClosureStart(ImmutableArray<CilInstruction> instructions, int end)
    {
        var at = end;
        while (at >= 0 && instructions[at].Operation == CilOperation.LoadField) at--;
        return at >= 0 && instructions[at].Operation is CilOperation.LoadArgument or CilOperation.LoadLocal ? at : null;
    }

    // Whether instructions [first, end) and [otherFirst, otherEnd) are the same operations on the same operands.
    private static bool SameCode(ImmutableArray<CilInstruction> instructions, int first, int end, int otherFirst,
        int otherEnd)
    {
        if (end - first != otherEnd - otherFirst) return false;
        for (var offset = 0; offset < end - first; offset++)
        {
            if (instructions[first + offset].Operation != instructions[otherFirst + offset].Operation ||
                instructions[first + offset].Operand != instructions[otherFirst + offset].Operand)
            {
                return false;
            }
        }
        return true;
    }

    // Whether the call hands on a body it holds: the body's value, which ends at `valueEnd` and is not a delegate made at
    // the call, follows a name that is not a constant. `values` counts what the body's code begins with: its value, and
    // the object of a field it is also stored in (`LoadAsync(name, _last = body)`). A delegate C# caches for another
    // argument inside the body's code (`Compose(body, x => x)`) reads as the one value it leaves. The name's code comes
    // before the body's, so there is an instruction before the body.
    private static bool HandsOn(ImmutableArray<CilInstruction> instructions, IIncomingBranches branches, int valueEnd,
        int values, IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods) =>
        !ThroughALocal(instructions, valueEnd) &&
        BeforeArguments(instructions, branches, valueEnd, values, methods, readsCaches: true) is { } beforeBody &&
        instructions[beforeBody].Operation != CilOperation.LoadString;

    // A delegate made at the call that a local carries to the argument (`newobj; stloc t; ldloc t`), so not a hand-on.
    private static bool ThroughALocal(ImmutableArray<CilInstruction> instructions, int at) =>
        at >= 3 &&
        instructions[at].Operation == CilOperation.LoadLocal &&
        instructions[at - 1].Operation == CilOperation.StoreLocal &&
        instructions[at - 1].Operand == instructions[at].Operand &&
        instructions[at - 2].Operation == CilOperation.NewObject &&
        instructions[at - 3].Operation is CilOperation.LoadFunction or CilOperation.LoadVirtualFunction;

    // The first instruction of C#'s cache of a delegate that ends at `end` and leaves the delegate: a static lambda's
    // (`ldsfld F; dup; brtrue next; pop; ldsfld <>9; ldftn; newobj; dup; stsfld F`, `next` right after it) or a closure's
    // (ClosureCacheStart). Null when the code is not one. An argument's code ends before the call, so `next` is there.
    private static int? CacheStart(ImmutableArray<CilInstruction> instructions, int end)
    {
        if (end >= 8 &&
            instructions[end].Operation == CilOperation.StoreStaticField &&
            instructions[end - 1].Operation == CilOperation.Duplicate &&
            instructions[end - 2].Operation == CilOperation.NewObject &&
            instructions[end - 3].Operation == CilOperation.LoadFunction &&
            instructions[end - 4].Operation == CilOperation.LoadStaticField &&
            instructions[end - 5].Operation == CilOperation.Pop &&
            instructions[end - 6].Operation == CilOperation.BranchIfTrue &&
            instructions[end - 6].Operand is CilOperand.BranchTarget { Offset: var next } &&
            next == instructions[end + 1].Offset &&
            instructions[end - 7].Operation == CilOperation.Duplicate &&
            instructions[end - 8].Operation == CilOperation.LoadStaticField &&
            instructions[end - 8].Operand == instructions[end].Operand)
        {
            return end - 8;
        }
        return SpilledIntoField(instructions, end) ? ClosureCacheStart(instructions, end - 5, end - 1) : null;
    }

    // The first instruction of the body argument whose delegate the ldftn at `loadFunction` makes: a cached static
    // lambda's guard (ldsfld <>9__, dup, brtrue, pop, ldsfld <>9, then the ldftn), or else the one value the delegate
    // closes over (a closure object, `this` or null). Null when neither is there.
    private static int? BodyStart(ImmutableArray<CilInstruction> instructions, IIncomingBranches branches,
        int loadFunction, IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        if (loadFunction >= 5 &&
            instructions[loadFunction - 1].Operation == CilOperation.LoadStaticField &&
            instructions[loadFunction - 2].Operation == CilOperation.Pop &&
            instructions[loadFunction - 3].Operation == CilOperation.BranchIfTrue &&
            instructions[loadFunction - 4].Operation == CilOperation.Duplicate &&
            instructions[loadFunction - 5].Operation == CilOperation.LoadStaticField)
        {
            return loadFunction - 5;
        }
        return BeforeArguments(instructions, branches, loadFunction - 1, 1, methods) is { } before ? before + 1 : null;
    }

    // The index of the last instruction before the `count` whole argument expressions that end at `end`. Each is read
    // back by what its instructions take from and leave on the stack: a proper tail of one expression leaves fewer
    // values than it takes, so the first point where the tail has left `count` values is where they begin. With
    // `readsCaches`, C#'s cache of a delegate (CacheStart) counts as the one value it leaves. Null when an instruction's
    // effect is not known here (a branch, say) or a branch from outside lands inside them.
    private static int? BeforeArguments(ImmutableArray<CilInstruction> instructions, IIncomingBranches branches,
        int end, int count, IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods, bool readsCaches = false)
    {
        if (count == 0) return end;
        var left = 0;
        for (var at = end; at >= 0; at--)
        {
            if (readsCaches && CacheStart(instructions, at) is { } start)
            {
                left++;
                at = start;
            }
            else if (StackEffect(instructions[at], methods) is { } effect)
            {
                left += effect.Pushes - effect.Pops;
            }
            else
            {
                return null;
            }
            if (left == count) return branches.EnteredFromOutside(at, end) ? null : at - 1;
        }
        return null;
    }

    // What a straight-line instruction takes from and leaves on the stack, for the kinds an argument is made of.
    private static (int Pops, int Pushes)? StackEffect(CilInstruction instruction,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        switch (instruction.Operation)
        {
            case CilOperation.Nop or CilOperation.Constrained or CilOperation.Readonly or CilOperation.Volatile or
                CilOperation.Unaligned:
                return (0, 0);
            case CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.LoadLocal or
                CilOperation.LoadLocalAddress or CilOperation.LoadInt32 or CilOperation.LoadInt64 or
                CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadNull or CilOperation.LoadString or
                CilOperation.LoadTypeToken or CilOperation.LoadFieldToken or CilOperation.LoadMethodToken or
                CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.LoadFunction or
                CilOperation.SizeOf:
                return (0, 1);
            case CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadObject or CilOperation.Box or
                CilOperation.Unbox or CilOperation.UnboxAny or CilOperation.CastClass or CilOperation.IsInstance or
                CilOperation.Negate or CilOperation.OnesComplement or CilOperation.ConvertInt32 or
                CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned or
                CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or CilOperation.ConvertFloat32 or
                CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or CilOperation.ConvertNumeric or
                CilOperation.CheckFinite or CilOperation.LoadArrayLength or CilOperation.NewArray or
                CilOperation.LoadVirtualFunction:
                return (1, 1);
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.Divide or
                CilOperation.DivideUnsigned or CilOperation.Remainder or CilOperation.RemainderUnsigned or
                CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or
                CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned or CilOperation.AddChecked or
                CilOperation.AddCheckedUnsigned or CilOperation.SubtractChecked or CilOperation.SubtractCheckedUnsigned or
                CilOperation.MultiplyChecked or CilOperation.MultiplyCheckedUnsigned or CilOperation.CompareEqual or
                CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or
                CilOperation.LoadArrayElement or CilOperation.LoadArrayElementAddress:
                return (2, 1);
            case CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject:
                if (instruction.Operand.CalledMethod() is not { } key || !methods.TryGetValue(key, out var method)) return null;
                var parameters = method.Signature.ParameterTypes.Length;
                if (instruction.Operation == CilOperation.NewObject) return (parameters, 1);
                return (parameters + (method.IsStatic ? 0 : 1), method.Signature.ReturnType == CliValueKind.Void ? 0 : 1);
            default:
                return null;
        }
    }

    // An await in an async method, which the compiler lowers from runtime-async IL, calls LoadAsync through a request
    // the lowering puts right before the call (RuntimeAsyncDirectSiteEmitter): `ldftn LoadAsync; call CallDirect`, after
    // `call ContextsMayChange; brtrue; ldc.i4; call <body>; br` where the callee runs a separate body, or
    // `call CallDirectVirtual`. The request takes nothing from the stack, so the call's arguments come before it.
    private static int RuntimeAsyncCallStart(ImmutableArray<CilInstruction> instructions, int at,
        IReadOnlyDictionary<EntityKey, MethodDefinitionModel> methods)
    {
        bool Calls(int index, string helper) =>
            index >= 0 && instructions[index].Operation == CilOperation.Call &&
            instructions[index].Operand.CalledMethod() is { } key && methods.TryGetValue(key, out var method) &&
            method.Name == helper;
        if (Calls(at, "CallDirectVirtual")) return at - 1;
        if (!Calls(at, "CallDirect") || at < 1 || instructions[at - 1].Operation != CilOperation.LoadFunction) return at;
        at -= 2;
        if (at >= 4 && instructions[at].Operation == CilOperation.Branch &&
            instructions[at - 1].Operation is CilOperation.Call or CilOperation.CallVirtual &&
            instructions[at - 2].Operation == CilOperation.LoadInt32 &&
            instructions[at - 3].Operation == CilOperation.BranchIfTrue && Calls(at - 4, "ContextsMayChange"))
        {
            at -= 5;
        }
        return at;
    }

    // A piece's name names its file beside the main module's, so it is the same on every file system and in a URL.
    private static bool IsPieceName(string name) =>
        name.Length is > 0 and <= 64 && name[0] != '-' &&
        name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    // A C# lambda's method (<Outer>b__0_0): nothing but its delegate's creation names it.
    private static bool IsLambda(string name) => name.StartsWith('<') && name.Contains(">b__", StringComparison.Ordinal);
}
