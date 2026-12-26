// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class ConstantCallReaderTests
{
    private static readonly MethodInfo Two = typeof(ConstantCallReaderTests).GetMethod(
        nameof(Take), BindingFlags.NonPublic | BindingFlags.Static, [typeof(string), typeof(int)])!;
    private static readonly MethodInfo Give = typeof(ConstantCallReaderTests).GetMethod(nameof(Text))!;

    private readonly IConstantCallReader _reader = ConstantRegexFactory.ConstantCalls();

    internal static void Take(string text, int number)
    {
    }

    public static string Text() => "";

    [Fact]
    public void ReadsEveryFormOfAConstant()
    {
        foreach (var number in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, -128, 127, 128, int.MinValue })
            Assert.Equal(["a", number], Assert.Single(Read(il =>
            {
                il.Emit(OpCodes.Ldstr, "a");
                Load(il, number);
                il.Emit(OpCodes.Call, Two);
            })));
    }

    [Fact]
    public void AValueThatIsNotAConstantIsUnknown() => Assert.Equal([null, null], Assert.Single(Read(il =>
    {
        var local = il.DeclareLocal(typeof(int));
        il.Emit(OpCodes.Call, Give);
        il.Emit(OpCodes.Ldloc, local);
        il.Emit(OpCodes.Call, Two);
    })));

    [Fact]
    public void ArithmeticOnConstantsIsUnknown() => Assert.Equal(["a", null], Assert.Single(Read(il =>
    {
        il.Emit(OpCodes.Ldstr, "a");
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ldc_I4_2);
        il.Emit(OpCodes.Or);
        il.Emit(OpCodes.Call, Two);
    })));

    [Fact]
    public void ADuplicateIsTheSameConstant() => Assert.Equal([["a", 1], ["a", 1]], Read(il =>
    {
        il.Emit(OpCodes.Ldstr, "a");
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Call, Two);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Call, Two);
    }));

    // `condition ? first : second`, whose value waits on the stack where the paths meet.
    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 2, null)]
    public void WherePathsMeetOnlyTheSameConstantStaysOne(int first, int second, int? expected) =>
        Assert.Equal(["a", expected], Assert.Single(Read(il =>
        {
            var other = il.DefineLabel();
            var end = il.DefineLabel();
            il.Emit(OpCodes.Ldstr, "a");
            il.Emit(OpCodes.Call, Give);
            il.Emit(OpCodes.Brtrue, other);
            Load(il, first);
            il.Emit(OpCodes.Br, end);
            il.MarkLabel(other);
            Load(il, second);
            il.MarkLabel(end);
            il.Emit(OpCodes.Call, Two);
        })));

    [Theory]
    [InlineData(5, 5)]
    [InlineData(6, null)]
    public void SeveralBranchesToOnePlaceAreMergedTogether(int third, int? expected) =>
        Assert.Equal(["a", expected], Assert.Single(Read(il =>
        {
            var end = il.DefineLabel();
            var next = il.DefineLabel();
            var last = il.DefineLabel();
            il.Emit(OpCodes.Ldstr, "a");
            il.Emit(OpCodes.Call, Give);
            il.Emit(OpCodes.Brtrue_S, next);
            Load(il, 5);
            il.Emit(OpCodes.Br, end);
            il.MarkLabel(next);
            il.Emit(OpCodes.Call, Give);
            il.Emit(OpCodes.Brtrue_S, last);
            Load(il, 5);
            il.Emit(OpCodes.Br, end);
            il.MarkLabel(last);
            Load(il, third);
            il.Emit(OpCodes.Br, end);
            il.MarkLabel(end);
            il.Emit(OpCodes.Call, Two);
        })));

    [Fact]
    public void ASwitchReachesEachOfItsTargetsWithTheStackItLeaves() => Assert.Equal([["a", 1], ["a", 1]], Read(il =>
    {
        var target = il.DefineLabel();
        il.Emit(OpCodes.Ldstr, "a");
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Switch, [target, target]);
        il.Emit(OpCodes.Call, Two);
        il.Emit(OpCodes.Ret);
        il.MarkLabel(target);
        il.Emit(OpCodes.Call, Two);
    }));

    [Fact]
    public void ALoopWithAnEmptyStackIsRead() => Assert.Equal(["a", 1], Assert.Single(Read(il =>
    {
        var top = il.DefineLabel();
        il.MarkLabel(top);
        il.Emit(OpCodes.Ldstr, "a");
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Call, Two);
        il.Emit(OpCodes.Br, top);
    })));

    [Fact]
    public void ABodyThatJumpsBackWithValuesOnTheStackHasNoKnownCalls() => Assert.Empty(Read(il =>
    {
        var top = il.DefineLabel();
        il.Emit(OpCodes.Ldstr, "a");
        il.MarkLabel(top);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Call, Two);
        il.Emit(OpCodes.Br, top);
    }));

    [Fact]
    public void CodeOnlyALaterBranchReachesStartsWithNothing() => Assert.Equal(["b", 2], Assert.Single(Read(il =>
    {
        var body = il.DefineLabel();
        var test = il.DefineLabel();
        il.Emit(OpCodes.Br, test);
        il.MarkLabel(body);
        il.Emit(OpCodes.Ldstr, "b");
        il.Emit(OpCodes.Ldc_I4_2);
        il.Emit(OpCodes.Call, Two);
        il.MarkLabel(test);
        il.Emit(OpCodes.Call, Give);
        il.Emit(OpCodes.Brtrue, body);
    })));

    [Fact]
    public void HandlersStartWithTheirExceptionAlone() => Assert.Equal([["f", 1], ["c", 2], ["l", 3], ["e", 4]], Read(il =>
    {
        void Known(string text, int number)
        {
            il.Emit(OpCodes.Ldstr, text);
            Load(il, number);
            il.Emit(OpCodes.Call, Two);
        }

        il.BeginExceptionBlock();
        il.BeginExceptionBlock();
        il.Emit(OpCodes.Nop);
        il.BeginExceptFilterBlock();
        il.Emit(OpCodes.Pop);
        Known("f", 1);
        il.Emit(OpCodes.Ldc_I4_1);
        il.BeginCatchBlock(null!);
        il.Emit(OpCodes.Pop);
        Known("c", 2);
        il.EndExceptionBlock();
        il.BeginFinallyBlock();
        Known("l", 3);
        il.EndExceptionBlock();
        Known("e", 4);
    }));

    [Fact]
    public void ReceiversConstructorsAndPointersTakeTheirSlots() => Assert.Equal(["a", 1], Assert.Single(Read(il =>
    {
        il.Emit(OpCodes.Ldstr, "a");
        il.Emit(OpCodes.Ldstr, "text");
        il.Emit(OpCodes.Callvirt, typeof(string).GetProperty("Length")!.GetMethod!);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldc_I4_S, (sbyte)'c');
        il.Emit(OpCodes.Ldc_I4_3);
        il.Emit(OpCodes.Newobj, typeof(string).GetConstructor([typeof(char), typeof(int)])!);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldftn, Give);
        il.EmitCalli(OpCodes.Calli, CallingConventions.Standard, typeof(string), [], null);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Call, Two);
    })));

    // One instruction for each number of values one can pop, on a stack that keeps the constants below them.
    [Fact]
    public void EveryInstructionPopsAndPushesWhatItsDefinitionSays() => Assert.Equal(["a", 7], Assert.Single(Read(il =>
    {
        void Unknown(int count)
        {
            for (var index = 0; index < count; index++) il.Emit(OpCodes.Ldnull);
        }

        il.Emit(OpCodes.Ldstr, "a");
        Load(il, 7);
        foreach (var (operation, pops, pushes) in new[]
        {
            (OpCodes.Nop, 0, 0), (OpCodes.Ldnull, 0, 1), (OpCodes.Pop, 1, 0), (OpCodes.Conv_I4, 1, 1), (OpCodes.Ldind_I4, 1, 1),
            (OpCodes.Ldlen, 1, 1), (OpCodes.Add, 2, 1), (OpCodes.Ldelem_I4, 2, 1), (OpCodes.Stind_I4, 2, 0), (OpCodes.Stind_I8, 2, 0),
            (OpCodes.Stind_R4, 2, 0), (OpCodes.Stind_R8, 2, 0), (OpCodes.Stind_Ref, 2, 0), (OpCodes.Cpblk, 3, 0), (OpCodes.Stelem_I4, 3, 0),
            (OpCodes.Stelem_I8, 3, 0), (OpCodes.Stelem_R4, 3, 0), (OpCodes.Stelem_R8, 3, 0), (OpCodes.Stelem_Ref, 3, 0),
        })
        {
            Unknown(pops);
            il.Emit(operation);
            for (var index = 0; index < pushes; index++) il.Emit(OpCodes.Pop);
        }
        Unknown(2);
        il.Emit(OpCodes.Stobj, typeof(int));
        Unknown(3);
        il.Emit(OpCodes.Stelem, typeof(int));
        Unknown(2);
        il.Emit(OpCodes.Stfld, typeof(EmittedMethod).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)[0]);
        il.Emit(OpCodes.Call, Two);
    })));

    [Fact]
    public void PathsThatMeetWithDifferentStacksAreNotCil() => Assert.Throws<BadImageFormatException>(() => Read(il =>
    {
        var end = il.DefineLabel();
        il.Emit(OpCodes.Call, Give);
        il.Emit(OpCodes.Brtrue, end);
        il.Emit(OpCodes.Ldc_I4_1);
        il.MarkLabel(end);
        il.Emit(OpCodes.Nop);
    }));

    [Fact]
    public void OnlyTheMethodsAskedForAreReported()
    {
        using var method = new EmittedMethod(il => il.Emit(OpCodes.Call, Give));

        Assert.Empty(_reader.Read(method.Metadata, method.Body, new HashSet<int>()));
    }

    [Fact]
    public void ACallKeepsItsPlaceAndInstruction()
    {
        using var method = new EmittedMethod(il =>
        {
            il.Emit(OpCodes.Ldstr, "a");
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Call, Two);
            il.Emit(OpCodes.Ret);
        });

        var call = Assert.Single(_reader.Read(method.Metadata, method.Body, Tokens(method.Metadata)));

        Assert.Equal((6, OpCodes.Call), (call.Offset, call.Operation));
        Assert.Contains(call.MethodToken, Tokens(method.Metadata));
    }

    [Fact]
    public void NullArgumentsAreRejected()
    {
        using var method = new EmittedMethod(il => il.Emit(OpCodes.Ret));
        var reader = new RawCilInstructionReader(new RawCilBranchTargetReader());
        var handlers = new HandlerStackReader();
        var effects = new DeclaredStackEffectReader();

        Assert.Throws<ArgumentNullException>(() => new ConstantCallReader(null!, handlers, effects));
        Assert.Throws<ArgumentNullException>(() => new ConstantCallReader(reader, null!, effects));
        Assert.Throws<ArgumentNullException>(() => new ConstantCallReader(reader, handlers, null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, method.Body, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(method.Metadata, null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(method.Metadata, method.Body, null!));
    }

    private object?[][] Read(Action<ILGenerator> body)
    {
        using var method = new EmittedMethod(il =>
        {
            body(il);
            il.Emit(OpCodes.Ret);
        });
        return [.. _reader.Read(method.Metadata, method.Body, Tokens(method.Metadata)).Select(call => call.Arguments.ToArray())];
    }

    private static HashSet<int> Tokens(MetadataReader metadata) => [.. metadata.MemberReferences
        .Where(handle => metadata.StringComparer.Equals(metadata.GetMemberReference(handle).Name, nameof(Take)))
        .Select(handle => MetadataTokens.GetToken(handle))];

    private static void Load(ILGenerator il, int number)
    {
        if (number is >= -1 and <= 8)
            il.Emit(new[]
            {
                OpCodes.Ldc_I4_M1, OpCodes.Ldc_I4_0, OpCodes.Ldc_I4_1, OpCodes.Ldc_I4_2, OpCodes.Ldc_I4_3, OpCodes.Ldc_I4_4,
                OpCodes.Ldc_I4_5, OpCodes.Ldc_I4_6, OpCodes.Ldc_I4_7, OpCodes.Ldc_I4_8,
            }[number + 1]);
        else if (number is >= sbyte.MinValue and <= sbyte.MaxValue)
            il.Emit(OpCodes.Ldc_I4_S, (sbyte)number);
        else
            il.Emit(OpCodes.Ldc_I4, number);
    }
}
