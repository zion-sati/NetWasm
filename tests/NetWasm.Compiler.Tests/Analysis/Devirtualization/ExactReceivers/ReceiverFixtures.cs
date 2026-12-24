// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using System.Diagnostics.CodeAnalysis;
using System;
using System.Linq;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

internal static class ReceiverFixtures
{
    public static readonly AssemblyIdentity Assembly = new("ExactReceiverFixture");
    public static readonly CliTypeIdentity Base = CliTypeIdentity.Named(Assembly, "", "Base", false);
    public static readonly CliTypeIdentity Derived = CliTypeIdentity.Named(Assembly, "", "Derived", false);
    public static readonly CliTypeIdentity Value = CliTypeIdentity.Named(Assembly, "", "Value", true);
    public static readonly CliTypeIdentity Integers = CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I4));
    public static readonly CliTypeIdentity Longs = CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I8));
    public static readonly CilOperand None = new CilOperand.None();

    public static MethodInstanceModel Method(CliTypeIdentity owner, CliTypeIdentity? returns = null, bool isStatic = false,
        bool isVirtual = false, bool isFinal = false, bool body = true, CliValueKind[]? parameters = null, int token = 1)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, parameters ?? []);
        if (returns is not null) signature = MethodSignatureModel.Create(returns);
        return new(new(new(Assembly, 0x06000000 + token), new(Assembly, 0x02000001), "M", isStatic, signature, body ? 1 : 0)
        {
            IsVirtual = isVirtual,
            IsFinal = isFinal,
        }, owner, [], signature);
    }

    public static CilInstruction At(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? None);

    public static CilMethodBody Body(IEnumerable<(CilOperation Operation, CilOperand? Operand)> steps,
        ImmutableArray<CliTypeIdentity> locals = default, ImmutableArray<CilExceptionRegion> regions = default) =>
        new(Method(Base, isStatic: true, token: 9).Definition, 4, [], [.. steps.Select((step, offset) => At(offset, step.Operation, step.Operand))])
        {
            LocalSignatureTypes = locals.IsDefault ? [] : locals,
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };

    // The producers of a body whose instructions start at these stack depths.
    public static StackSlotProducers Producers(CilMethodBody body, params int[] depths) =>
        new(body, depths.Select((depth, offset) => (offset, depth)).ToDictionary(
            pair => pair.offset,
            pair => ImmutableArray.CreateRange(Enumerable.Repeat(CliValueKind.ManagedReference, pair.depth))));

    public sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    public sealed class Bodies(CilMethodBody? body) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? read) => (read = body) is not null;

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? read) => (read = body) is not null;
    }
}
