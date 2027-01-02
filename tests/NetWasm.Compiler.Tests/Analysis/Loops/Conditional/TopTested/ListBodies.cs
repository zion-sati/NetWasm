// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional.TopTested;

// foreach over a list whose enumerator was inlined, line by line as the pipeline hands it over. A line starting with a colon
// names the next instruction; the operands of the others are locals, arguments, constants, fields or such names.
// Arguments: the list, the first index, the version it was read at, and the limit. Locals: the index, the list, its copy, the
// element, a sum, a 0 and an array.
internal static class ListBodies
{
    public const string Entry = "ldarg 0; stloc 1; ldarg 1; stloc 0; br start; ";
    public const string SearchBody = ":body; ldloc 3; ldarg 3; ble start; br found; ";
    public const string SumBody = ":body; ldloc 3; ldarg 3; ble start; ldloc 4; ldloc 3; add; stloc 4; br start; ";
    public const string Copy = ":start; nop; ldloc 1; stloc 2; ";
    public const string VersionTest = "ldarg 2; ldloc 1; ldfld Version; beq same; ldc -7; ret; :same; ";
    public const string SizeTest = "ldloc 0; ldloc 2; ldfld Size; bge.un end; ";
    public const string Element = "ldloc 2; ldfld Items; ldloc 0; ldelem; stloc 3; ";
    public const string Next = "ldloc 0; ldc 1; add; stloc 0; br body; ";
    public const string Exits = ":end; ldloc 4; ret; :found; ldloc 0; ret";

    public static CilMethodBody Assemble(string source)
    {
        var lines = source.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var labels = new Dictionary<string, int>();
        var count = 0;
        foreach (var line in lines)
        {
            if (line[0] == ':') labels.Add(line[1..], count);
            else count++;
        }
        CilInstruction[] code = [.. lines.Where(static line => line[0] != ':').Select(line => Instruction(line.Split(' '), labels))];
        var assembly = new AssemblyIdentity("fixture");
        var list = CliTypeIdentity.Named(assembly, "Fixture", "NumberList", isValueType: false);
        CliTypeIdentity[] locals = [I4, list, list, I4, I4, I4, CliTypeIdentity.SzArray(I4)];
        return new(new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.I4), 1),
            8, [.. locals.Select(static local => local.StackKind)],
            [.. code.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })])
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    private static CilInstruction Instruction(string[] line, Dictionary<string, int> labels) => line switch
    {
        ["ldloc", var index] => Local(int.Parse(index, CultureInfo.InvariantCulture)),
        ["stloc", var index] => Store(int.Parse(index, CultureInfo.InvariantCulture)),
        ["ldarg", var index] => Arg(int.Parse(index, CultureInfo.InvariantCulture)),
        ["ldc", var value] => Int(int.Parse(value, CultureInfo.InvariantCulture)),
        ["ldfld", var name] => new(0, 0, CilOperation.LoadField, new CilOperand.FieldInstance(Field(name))),
        ["ldelem"] => new(0, 0, CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(I4)),
        [var operation] => I(operation switch
        {
            "nop" => CilOperation.Nop,
            "add" => CilOperation.Add,
            "mul" => CilOperation.Multiply,
            "ldlen" => CilOperation.LoadArrayLength,
            "conv.i4" => CilOperation.ConvertInt32,
            _ => CilOperation.Return,
        }),
        [var branch, var label] => To(branch switch
        {
            "br" => CilOperation.Branch,
            "leave" => CilOperation.Leave,
            "beq" => CilOperation.BranchIfEqual,
            "bne.un" => CilOperation.BranchIfNotEqual,
            "brtrue" => CilOperation.BranchIfTrue,
            "brfalse" => CilOperation.BranchIfFalse,
            "ble" => CilOperation.BranchIfLessThanOrEqualSigned,
            "bgt" => CilOperation.BranchIfGreaterThanSigned,
            "blt" => CilOperation.BranchIfLessThanSigned,
            "blt.un" => CilOperation.BranchIfLessThanUnsigned,
            "bge" => CilOperation.BranchIfGreaterThanOrEqualSigned,
            _ => CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        }, labels[label]),
        _ => throw new NotSupportedException(string.Join(' ', line)),
    };

    // The list's fields, by their definitions.
    public static IFieldRepository Fields { get; } = new ListFields();

    private sealed class ListFields : IFieldRepository
    {
        private static readonly string[] s_names = ["Items", "Size", "Version"];

        public FieldDefinitionModel GetField(EntityKey key) => s_names.Select(Field).Single(field => field.Definition.Key == key).Definition;
    }

    private static FieldInstanceModel Field(string name)
    {
        var assembly = new AssemblyIdentity("fixture");
        var type = name == "Items" ? CliTypeIdentity.SzArray(I4) : I4;
        return new(new FieldDefinitionModel(new(assembly, 0x04000000 + name.Length), new(assembly, 0x02000002), name, type.StackKind, false) { SignatureType = type },
            CliTypeIdentity.Named(assembly, "Fixture", "NumberList", isValueType: false), type);
    }
}
