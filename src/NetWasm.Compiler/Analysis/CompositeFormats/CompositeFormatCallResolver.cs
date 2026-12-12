// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

internal interface ICompositeFormatCallResolver
{
    // The call when the instruction calls string.Format(string, object...) or string.Format(IFormatProvider, string,
    // object...) with one to three objects, directly or through a method whose body only passes its parameters on to
    // it, as each library's SR.Format does, or StringBuilder.AppendFormat of those parameters; null for any other
    // instruction. CoreLib's SR.Format writes its arguments after the key instead under
    // System.Resources.UseSystemResourceKeys, so its body is read past the branch the project's switches decide: where
    // they leave `string.Join(", ", resourceFormat, p1...)`, or for an array `resourceFormat + ", " +
    // string.Join(", ", args)`, the call is one of keys.
    CompositeFormatCall? Resolve(CilInstruction instruction);
}

// How many objects follow the format, and whether a provider comes before it; for the params overload, an array of
// them, whose length the call site decides. Keys: the format is a resource key the call writes, each argument's
// ToString() after it, all separated by ", " (nothing for null), as string.Join over the key and the objects does.
// Builder: StringBuilder.AppendFormat, which appends the text to the builder below the provider and returns the builder.
internal readonly record struct CompositeFormatCall(int Arguments, bool Provider, bool Params = false, bool Keys = false,
    bool Builder = false);

internal sealed class CompositeFormatCallResolver(
    ICalledMethodResolver calledMethods,
    ICalleeMethodBodyReader calleeBodies,
    ISwitchDecidedBranchPruner switchDecided) : ICompositeFormatCallResolver
{
    private const int MaximumArguments = 3;

    // How many forwarders a call may pass through to reach string.Format, as a namespace's SR.Format forwards to
    // CoreLib's, which forwards to it.
    private const int MaximumForwarders = 4;

    // By method: the call it makes, or none for a method that neither is string.Format nor passes its parameters on.
    private readonly ConcurrentDictionary<EntityKey, CompositeFormatCall?> _methods = new();

    public CompositeFormatCall? Resolve(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            calledMethods.Resolve(instruction) is not { } method)
        {
            return null;
        }
        return _methods.GetOrAdd(method.Definition.Key, _ => Call(method, 0));
    }

    // The call a method makes when it is string.Format or StringBuilder.AppendFormat or forwards to string.Format,
    // through at most MaximumForwarders others.
    private CompositeFormatCall? Call(MethodInstanceModel method, int forwarders) =>
        Shape(method) is not { } shape ? null
        : shape.Builder || IsFormat(method) ? shape
        : forwarders < MaximumForwarders ? Forwards(method, shape, forwarders)
        : null;

    // A static, non-virtual, non-generic method returning a string, or StringBuilder's instance AppendFormat, of an
    // optional IFormatProvider, a string and one to three objects or an array of objects. A static virtual one answers
    // by the type its constrained. prefix names.
    private static CompositeFormatCall? Shape(MethodInstanceModel method)
    {
        var definition = method.Definition;
        var parameters = definition.Signature.ParameterSignatureTypes;
        var builder = !definition.IsStatic && definition.Name == "AppendFormat" && IsBuilder(method.DeclaringType) &&
            IsBuilder(definition.Signature.ReturnSignatureType);
        if (!(definition.IsStatic || builder) || definition.IsVirtual || definition.GenericArity != 0 ||
            !method.DeclaringType.TypeArguments.IsEmpty || parameters.Length < 2 ||
            !(builder || IsString(definition.Signature.ReturnSignatureType)))
        {
            return null;
        }
        return Parameters(parameters) is { } call ? call with { Builder = builder } : null;
    }

    private static CompositeFormatCall? Parameters(ImmutableArray<CliTypeIdentity> parameters)
    {
        var provider = parameters[0].FullName == "System.IFormatProvider";
        var first = provider ? 2 : 1;
        if (parameters.Length - first is < 1 or > MaximumArguments || !IsString(parameters[first - 1]))
        {
            return null;
        }
        if (parameters.Length - first == 1 &&
            parameters[first] is { Shape: CliTypeShape.SzArray, ElementType.CanonicalName: "primitive:object" })
        {
            return new CompositeFormatCall(0, provider, Params: true);
        }
        for (var index = first; index < parameters.Length; index++)
        {
            if (parameters[index].CanonicalName != "primitive:object")
            {
                return null;
            }
        }
        return new CompositeFormatCall(parameters.Length - first, provider);
    }

    private static bool IsFormat(MethodInstanceModel method) =>
        method.Definition.Name == "Format" && method.DeclaringType.CanonicalName == "primitive:string";

    // Its body loads each parameter in order, calls string.Format (or a forwarder to it) with them and returns what it
    // returns, the call it reaches; or it joins the key and its objects (JoinSteps, ArrayJoinSteps), a call of keys. A
    // params forwarder may first return the format for a null array, as `args is null ? format : string.Format(format,
    // args)` does: a call that passes an array it builds reaches string.Format all the same.
    private CompositeFormatCall? Forwards(MethodInstanceModel method, CompositeFormatCall shape, int forwarders)
    {
        var parameters = (shape.Params ? 1 : shape.Arguments) + (shape.Provider ? 2 : 1);
        if (!calleeBodies.TryReadMethodBody(method, out var read) || !read.ExceptionRegions.IsEmpty)
        {
            return null;
        }
        var body = switchDecided.Prune(read);
        if (!shape.Provider && (shape.Params ? Matches(body, ArrayJoinSteps) : Matches(body, JoinSteps(parameters))))
        {
            return shape with { Keys = true };
        }
        if (shape.Params && body.Instructions.Length == parameters + 6 &&
            Loads(body.Instructions[0], parameters - 1) &&
            body.Instructions[1] is { Operation: CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var nullTarget } } &&
            nullTarget == body.Instructions[parameters + 4].Offset &&
            Loads(body.Instructions[parameters + 4], parameters - 2) &&
            body.Instructions[parameters + 5].Operation == CilOperation.Return)
        {
            body = body with { Instructions = body.Instructions.Slice(2, parameters + 2) };
        }
        if (body.Instructions.Length != parameters + 2)
        {
            return null;
        }
        for (var index = 0; index < parameters; index++)
        {
            if (!Loads(body.Instructions[index], index))
            {
                return null;
            }
        }
        var call = body.Instructions[parameters];
        // A Format overload of no supported shape (a span's or a CompositeFormat's, whose parameters a forwarder's
        // in-order loads cannot fill in valid IL) has no call, so no forwarder reaches it.
        return call.Operation == CilOperation.Call &&
            calledMethods.Resolve(call) is { } target &&
            Call(target, forwarders + 1) is { } reached && reached with { Keys = false } == shape &&
            body.Instructions[parameters + 1].Operation == CilOperation.Return
                ? reached
                : null;
    }

    // `string.Join(", ", p0, p1...)` over the parameters as C# builds it: the separator, an inline array of objects
    // made in local 0, each parameter in order stored to its element, the array read as a span and passed to
    // string.Join(string, ReadOnlySpan<object>), whose string is returned. What follows the return (the branch the
    // switches left out) never runs, as no branch leaves the instructions before it.
    private static bool Matches(CilMethodBody body, string[] steps) =>
        body.Instructions.Length >= steps.Length &&
        body.Instructions.Take(steps.Length).Select(Step).SequenceEqual(steps, StringComparer.Ordinal);

    private static string[] JoinSteps(int parameters) =>
    [
        Step(CilOperation.LoadString, new CilOperand.UserString(", ")),
        Step(CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        nameof(CilOperation.InitializeObject),
        .. Enumerable.Range(0, parameters).SelectMany(static parameter => new[]
        {
            Step(CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
            Step(CilOperation.LoadInt32, new CilOperand.ConstantI4(parameter)),
            "Call InlineArrayElementRef",
            Step(CilOperation.LoadArgument, new CilOperand.Index(parameter)),
            Step(CilOperation.StoreObject, new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference))),
        }),
        Step(CilOperation.LoadLocalAddress, new CilOperand.Index(0)),
        Step(CilOperation.LoadInt32, new CilOperand.ConstantI4(parameters)),
        "Call InlineArrayAsReadOnlySpan",
        "Call string.Join(primitive:string,[NetWasm.CoreLib]System.ReadOnlySpan`1<primitive:object>)",
        Step(CilOperation.Return, new CilOperand.None()),
    ];

    // `args is null ? format : format + ", " + string.Join(", ", args)`, as C# builds it for a params array: a call that
    // passes an array it builds (so never null) writes the key, ", " and the elements joined by ", ", each by its
    // ToString(), which is the key's format with that many arguments.
    private static readonly string[] ArrayJoinSteps =
    [
        Step(CilOperation.LoadArgument, new CilOperand.Index(1)),
        nameof(CilOperation.BranchIfFalse),
        Step(CilOperation.LoadArgument, new CilOperand.Index(0)),
        Step(CilOperation.LoadString, new CilOperand.UserString(", ")),
        Step(CilOperation.LoadString, new CilOperand.UserString(", ")),
        Step(CilOperation.LoadArgument, new CilOperand.Index(1)),
        "Call string.Join(primitive:string,primitive:object[])",
        "Call string.Concat(primitive:string,primitive:string,primitive:string)",
        Step(CilOperation.Return, new CilOperand.None()),
    ];

    // An instruction as JoinSteps names it: a call by its method's name (a string method's with its parameter types),
    // initobj without the type it makes (CoreLib's InlineArray2 or a compiler-made one), anything else as it reads.
    private static string Step(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Call => "Call " + Called(((CilOperand.MethodInstance)instruction.Operand).Value),
        CilOperation.InitializeObject or CilOperation.BranchIfFalse => instruction.Operation.ToString(),
        _ => Step(instruction.Operation, instruction.Operand),
    };

    private static string Step(CilOperation operation, CilOperand? operand) => $"{operation} {operand}";

    private static string Called(MethodInstanceModel method) => IsString(method.DeclaringType)
        ? $"string.{method.Definition.Name}({string.Join(",", method.Definition.Signature.ParameterSignatureTypes.Select(static type => type.CanonicalName))})"
        : method.Definition.Name;

    private static bool IsString(CliTypeIdentity type) => type.CanonicalName == "primitive:string";

    private static bool IsBuilder(CliTypeIdentity type) => type.FullName == "System.Text.StringBuilder";

    private static bool Loads(CilInstruction instruction, int parameter) =>
        instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } &&
        argument == parameter;
}
