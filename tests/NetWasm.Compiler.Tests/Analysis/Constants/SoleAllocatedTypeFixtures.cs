// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;

// The methods and programs the sole allocated type tests share.
internal static class SoleAllocatedTypeFixtures
{
    public static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    // A method of this metadata token whose body is these instructions.
    public static ManagedMethodBody Managed(int token, params CilInstruction[] instructions) => Managed(Method(token), instructions);

    public static ManagedMethodBody Managed(MethodInstanceModel method, params CilInstruction[] instructions)
    {
        var body = new CilMethodBody(method.Definition, 4, [], [.. instructions]) { MethodInstance = method };
        return new ManagedMethodBody(method, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }

    // A method that only returns.
    public static ManagedMethodBody Trivial(int token = 1) => Managed(
        token, Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Instruction(1, CilOperation.Return));

    public static ReachableProgram Program(params ManagedMethodBody[] methods) =>
        ConstantArgumentProgramReducerTests.Program(methods[0]) with
        {
            Methods = methods.ToDictionary(method => method.Method.Definition.Key).ToProgramDictionary(),
        };

    public static ImmutableArray<CilInstruction> Instructions(params CilInstruction[] instructions) => [.. instructions];
}

internal sealed class EveryTypeCompatible : ITypeRelationshipClassifier
{
    public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
        new(TypeRelationshipCharacteristics.Hierarchy);
}

// The named candidates are assignable to their targets, and nothing else is.
internal sealed class PairsAssignable(HashSet<(CliTypeIdentity Candidate, CliTypeIdentity Target)> pairs) : ITypeRelationshipClassifier
{
    public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) =>
        new(pairs.Contains((candidate, target)) ? TypeRelationshipCharacteristics.Hierarchy : TypeRelationshipCharacteristics.None);
}

// Every type's keys are unknown, so every allocated type is classified.
internal sealed class UnboundedKeys : ITypeRelationshipKeyResolver
{
    public TypeRelationshipKeys Resolve(CliTypeIdentity type) => new(type.CanonicalName, new HashSet<string>(), true);
}

// The listed types' keys; any other type is the static type, keyed "static".
internal sealed class NamedKeys(Dictionary<CliTypeIdentity, TypeRelationshipKeys> keys) : ITypeRelationshipKeyResolver
{
    public TypeRelationshipKeys Resolve(CliTypeIdentity type) =>
        keys.GetValueOrDefault(type) ?? new("static", new HashSet<string> { "static" }, false);
}

internal sealed class UnchangedMethods : IMethodSpecializer
{
    public CilMethodBody Rewrite(CilMethodBody body) => body;
}
