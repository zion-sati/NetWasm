// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.RvaSpans;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RvaSpans;

// What the span tests share: a ReadOnlySpan<int> local assigned from four elements of RVA data, its two fields and a
// field of the same name on another struct. Instruction offsets are their indices.
internal static class RvaSpanFixtures
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    public static readonly CliTypeIdentity Span = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System", "ReadOnlySpan`1", isValueType: true), [IntType]);

    public static readonly CilOperand.ReadOnlySpanData Data = new(
        new FieldInstanceModel(new(new(Assembly, 0x04000001), new(Assembly, 0x02000002), "Data", IntType, true),
            CliTypeIdentity.Named(Assembly, "Fixture", "Data", isValueType: false), IntType),
        Span, IntType, 4);

    public static readonly FieldInstanceModel Length = Field(0x04000002, "_length", Span);

    public static readonly FieldInstanceModel Reference = Field(0x04000003, "_reference", Span);

    public static readonly FieldInstanceModel Other = Field(
        0x04000004, "_length", CliTypeIdentity.Named(Assembly, "Fixture", "Other", isValueType: true));

    // static void Run(), with the given locals (each a ReadOnlySpan<int> unless said otherwise).
    public static CilMethodBody Body(Func<CilBuilder, CilBuilder> write, params CliTypeIdentity[] locals)
    {
        var types = locals.Length == 0 ? [Span] : locals;
        return new(new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
                MethodSignatureModel.Create(CliValueKind.Void), types.Length), 2, [.. types.Select(static _ => CliValueKind.ValueType)],
            write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. types],
        };
    }

    public static RvaSpanCandidates Candidates(params (int Local, RvaSpanDefinition Definition, int[] Uses)[] entries) => new(
        entries.ToDictionary(entry => entry.Local, entry => entry.Definition),
        entries.ToDictionary(entry => entry.Local, entry => (IReadOnlyList<int>)entry.Uses));

    private static FieldInstanceModel Field(int token, string name, CliTypeIdentity declaringType) =>
        new(new(new(Assembly, token), new(Assembly, 0x02000003), name, IntType, false), declaringType, IntType);

    extension(CilBuilder code)
    {
        // span = RVA data, as two instructions: the producer and the store.
        public CilBuilder AssignSpan(int local = 0) => code.Op(CilOperation.CreateReadOnlySpanFromRva, Data)
            .Local(CilOperation.StoreLocal, local);

        // _ = span.Length, as inlining leaves it: the address, the field load and a pop.
        public CilBuilder ReadSpanLength(int local = 0) => code.Local(CilOperation.LoadLocalAddress, local)
            .Op(CilOperation.LoadField, new CilOperand.FieldInstance(Length)).Op(CilOperation.Pop);
    }
}
