// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// In a JavaScript host EngineStack counts the methods that check the execution stack as they run: each such method
// enters the runtime's count in its prologue and leaves it at each return, and a check reads how far the count rose
// since the host last answered (DepthRise) or restarts it there (DepthAnchor).
public sealed class StackCheckDepthEmissionTests
{
    private static readonly RuntimeImportSelection Counting =
        new(WasmModuleProfile.CoreApplication, false, IncludeStackCheckDepth: true);

    [Fact]
    public void DepthRiseCallsTheRuntimeAndPublishesItsResult()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var request = Counted(EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.StackCheckDepthRise, []));
        var code = new RecordingInstructionWriter();

        new StackCheckDepthRiseIntrinsicEmitter(imports).Emit(request, code);

        var instructions = code.ToInstructions();
        Assert.Equal([WasmOpcodes.Call, WasmOpcodes.LocalSet], instructions.Select(instruction => instruction.Opcode));
        Assert.Equal((uint)imports.Resolve(RuntimeImportSymbol.StackCheckDepthRise,
                request.Instruction.Target.RuntimeImportSelection),
            instructions[0].Operand.UnsignedValue);
        Assert.Equal((uint)request.Local(0, CliValueKind.I4), instructions[1].Operand.UnsignedValue);
    }

    [Fact]
    public void DepthAnchorCallsTheRuntime()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var request = Counted(EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.StackCheckDepthAnchor, []));
        var code = new RecordingInstructionWriter();

        new StackCheckDepthAnchorIntrinsicEmitter(imports).Emit(request, code);

        var instruction = Assert.Single(code.ToInstructions());
        Assert.Equal(WasmOpcodes.Call, instruction.Opcode);
        Assert.Equal((uint)imports.Resolve(RuntimeImportSymbol.StackCheckDepthAnchor,
                request.Instruction.Target.RuntimeImportSelection),
            instruction.Operand.UnsignedValue);
    }

    // The four functions come last of the optional imports, and only a program that counts has them.
    [Fact]
    public void OnlyAProgramThatCountsImportsTheDepthCount()
    {
        var catalog = WasmRuntimeImports.CreateCatalog();
        var silent = Counting with { IncludeStackCheckDepth = false };
        RuntimeImportSymbol[] symbols =
        [
            RuntimeImportSymbol.StackCheckDepthEnter, RuntimeImportSymbol.StackCheckDepthLeave,
            RuntimeImportSymbol.StackCheckDepthRise, RuntimeImportSymbol.StackCheckDepthAnchor,
        ];

        Assert.All(symbols, symbol => Assert.True(Counting.Includes(symbol)));
        Assert.All(symbols, symbol => Assert.False(silent.Includes(symbol)));
        var counted = catalog.Resolve(Counting);
        Assert.Equal(
            ["stack_check_depth_enter", "stack_check_depth_leave", "stack_check_depth_rise", "stack_check_depth_anchor"],
            counted.Skip(counted.Length - 4).Select(import => import.Name));
        Assert.Equal(catalog.Resolve(silent), counted.RemoveRange(counted.Length - 4, 4));
        Assert.Equal(
            CliValueKind.I4,
            counted.Single(import => import.Name == "stack_check_depth_rise").Type.Result);
    }

    // A method that checks enters the count at entry and leaves it at each return; any other method, neither.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACountedMethodEntersAndLeavesTheCount(bool counts)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(WasmTarget.Wasm32));
        var program = new FakeProgram();
        var imports = WasmRuntimeImports.CreateCatalog();
        var context = CreateMethodEmissionContext() with
        {
            CountsStackChecks = counts,
            RuntimeImportSelection = CreateMethodEmissionContext().RuntimeImportSelection with
            {
                IncludeStackCheckDepth = true,
            },
        };
        var entry = new RecordingInstructionWriter();
        var exit = new RecordingInstructionWriter();

        CreateMethodFrameEntry(program, layouts, imports).Emit(
            entry, new StructuredMethodHeader(program.GetMethod(EntryKey), null, 1, [], [], []), context);
        CreateMethodFrameExit(imports).Emit(exit, context);

        int Calls(RecordingInstructionWriter code, RuntimeImportSymbol symbol) => code.ToInstructions().Count(
            instruction => instruction.Opcode == WasmOpcodes.Call &&
                instruction.Operand.UnsignedValue == (uint)imports.Resolve(symbol, context.RuntimeImportSelection));
        Assert.Equal(counts ? 1 : 0, Calls(entry, RuntimeImportSymbol.StackCheckDepthEnter));
        Assert.Equal(0, Calls(entry, RuntimeImportSymbol.StackCheckDepthLeave));
        Assert.Equal(counts ? 1 : 0, Calls(exit, RuntimeImportSymbol.StackCheckDepthLeave));
        Assert.Equal(0, Calls(exit, RuntimeImportSymbol.StackCheckDepthEnter));
    }

    [Fact]
    public void RejectsMissingCollaboratorAndArguments()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var rise = new StackCheckDepthRiseIntrinsicEmitter(imports);
        var anchor = new StackCheckDepthAnchorIntrinsicEmitter(imports);
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.StackCheckDepthAnchor, []);

        Assert.Throws<ArgumentNullException>(() => new StackCheckDepthRiseIntrinsicEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => new StackCheckDepthAnchorIntrinsicEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => rise.Emit(null!, new RecordingInstructionWriter()));
        Assert.Throws<ArgumentNullException>(() => rise.Emit(request, null!));
        Assert.Throws<ArgumentNullException>(() => anchor.Emit(null!, new RecordingInstructionWriter()));
        Assert.Throws<ArgumentNullException>(() => anchor.Emit(request, null!));
    }

    private static RuntimeIntrinsicEmissionRequest Counted(RuntimeIntrinsicEmissionRequest request) => request with
    {
        Call = request.Call with
        {
            Instruction = request.Instruction with
            {
                Target = request.Instruction.Target with
                {
                    RuntimeImportSelection = request.Instruction.Target.RuntimeImportSelection with
                    {
                        IncludeStackCheckDepth = true,
                    },
                },
            },
        },
    };
}
