// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

// A program of a method an edit changes and others, and that method analyzed anew.
internal static class KeptProgramFixtures
{
    public static readonly MethodInstanceModel Edited = EditedMethodFixtures.Method(0x06000001);
    public static readonly MethodInstanceModel Other = EditedMethodFixtures.Method(0x06000002);

    public static CilInstruction StaticTypeObject { get; } =
        new(0, 1, CilOperation.MaterializeType, new CilOperand.TypeIdentity(CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Unit", false)));

    public static CilInstruction Load(string text) => new(0, 1, CilOperation.LoadString, new CilOperand.UserString(text));

    public static ManagedMethodBody Body(MethodInstanceModel method, params CilInstruction[] instructions) => ValidationTestData.ManagedMethodBody(
        [.. instructions.Append(new(0, 1, CilOperation.Return, new CilOperand.None())).Select(static (instruction, index) =>
            instruction with { Offset = index, NextOffset = index + 1 })], method.Definition, method);

    public static ReachableProgram Kept(params (MethodInstanceModel Method, string[] Strings)[] methods) =>
        Kept([.. methods.Select(static method => Body(method.Method, [.. method.Strings.Select(Load)]))]);

    public static ReachableProgram Kept(params ManagedMethodBody[] bodies) => new(null,
        bodies.Where(static body => !body.Method.IsConstructed).ToProgramDictionary(static body => body.Method.Definition.Key, static body => body),
        ProgramCollections.EmptySet<EntityKey>(), ProgramCollections.EmptySet<EntityKey>(), [],
        [.. bodies.SelectMany(static body => body.Body.Instructions).Select(static instruction => (instruction.Operand as CilOperand.UserString)?.Value).OfType<string>()],
        [], [], [], [], [])
    {
        ConstructedMethods = bodies.Where(static body => body.Method.IsConstructed)
            .ToProgramDictionary(static body => body.Method.CanonicalName, static body => body),
    };

    // The method as it is analyzed after the edit.
    public static ReachableMethodAnalysis Analyzed(MethodInstanceModel method, params string[] strings)
    {
        var analysis = EditedMethodFixtures.Analysis(method);
        return analysis with { Body = Body(method, [.. strings.Select(Load)]), Instructions = analysis.Instructions with { Strings = [.. strings] } };
    }

    public static ImmutableDictionary<string, MethodInstanceModel> Named(MethodInstanceModel method) =>
        ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(method.CanonicalName, method);

    private static ProgramDictionary<TKey, ManagedMethodBody> ToProgramDictionary<TKey>(this IEnumerable<ManagedMethodBody> bodies,
        Func<ManagedMethodBody, TKey> key, Func<ManagedMethodBody, ManagedMethodBody> value) where TKey : notnull =>
        ProgramCollections.Adopt(bodies.ToDictionary(key, value));
}
