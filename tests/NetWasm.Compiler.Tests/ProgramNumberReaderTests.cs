// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Tests;

/// <summary>
/// The code of a method that a compile keeps is given its program's new numbers by the next one. An emitter that chose code by a
/// number's value would keep a choice that the new number may not lead to, so only these types read one: what lays the data
/// out, writes the instruction, keeps the numbers or writes functions that every compile makes again. An emitter writes a number
/// with WasmInstruction.Constant and has IProgramNumberOrderer order numbers.
/// </summary>
public sealed class ProgramNumberReaderTests
{
    private static readonly string[] Readers =
    [
        // Written again by every compile: the program's data, and its functions no method is.
        "DelegateDispatchEmitter", "ExceptionClauseTableEncoder", "RuntimeCoreInitializer", "RuntimeFunctionAppender",
        "StackTraceMethodPlanBuilder", "StaticInitializerFailurePlanner", "StaticInitializerFunctionPlanner", "WasmModuleEmitter",
        // The number as an instruction holds it, and the orders.
        "NumberConstant", "ProgramNumberOrderer",
        // The names of a method's lines, found by the method's number in the same compile.
        "LocationSymbolLookup",
        // What is kept of the answers and the code, and gives a kept method the numbers of this compile.
        "RecordingFunctionIndexResolver", "UnitCodeNumbersCodec", "UnitCodeRenumberer", "UnitFingerprintBuilder", "UnitModelWriter", "UnitOrderCodec",
        "UnitOrderComparer", "UnitSegment", "UnitSegmentNumbers", "UnitSegmentWriter",
    ];

    [Fact]
    public void NoEmitterReadsANumber()
    {
        var readers = typeof(WasmInstruction).Assembly.GetTypes()
            .Where(type => Methods(type).Any(Reads))
            .Select(type => Outermost(type).Name)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(Readers.Order(StringComparer.Ordinal).SequenceEqual(readers), string.Join(Environment.NewLine, readers));
    }

    private static IEnumerable<MethodBase> Methods(Type type)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        return type.GetMethods(all).Concat<MethodBase>(type.GetConstructors(all));
    }

    private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

    // Any call whose token is that of the property, which the bytes of another instruction could only hold by chance.
    private static bool Reads(MethodBase method)
    {
        if (method.GetMethodBody()?.GetILAsByteArray() is not { } code) return false;
        for (var at = 0; at + sizeof(int) < code.Length; at++)
        {
            if (code[at] == OpCodes.Call.Value && Called(method, BitConverter.ToInt32(code, at + 1)) is { Name: "get_Value" or "get_Offset" } called &&
                called.DeclaringType == typeof(ProgramNumber))
                return true;
        }
        return false;
    }

    private static MethodBase? Called(MethodBase caller, int token)
    {
        if (token >> 24 is not (0x06 or 0x0A)) return null;
        try
        {
            return caller.Module.ResolveMethod(token, caller.DeclaringType!.IsGenericType ? caller.DeclaringType.GetGenericArguments() : null,
                caller.IsGenericMethod ? caller.GetGenericArguments() : null);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
