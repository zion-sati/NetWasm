// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;

internal sealed class KeyJoinRecognizer : IKeyJoinRecognizer
{
    public bool Recognizes(CilMethodBody body, CompositeFormatCall shape)
    {
        ArgumentNullException.ThrowIfNull(body);
        return !shape.Provider && (shape.Params ? Matches(body, ArrayJoinSteps) : Matches(body, JoinSteps(shape.Parameters)));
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
}
