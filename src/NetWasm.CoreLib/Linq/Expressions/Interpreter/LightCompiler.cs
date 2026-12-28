// Portions derived from dotnet/runtime System.Linq.Expressions at commit
// deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements. The .NET
// Foundation licenses this file to you under the MIT license.
// NetWasm adaptation: a lambda of up to 16 parameters, with a result or void, runs. Values are held boxed, a nullable as
// null or its underlying value's box. The operator nodes run for the types upstream's do, lifted or not, and those that
// carry an expression-executable MethodInfo run it as a call; fields, properties, methods and constructors run through
// the member execution layer. Trees outside the profile (user-defined conditional logic, by-ref parameters, a runtime
// class's New(Type), dynamic nodes) are rejected while compiling, before any application code runs.

using System.Dynamic.Utils;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Linq.Expressions.Interpreter
{
    internal sealed class LightCompiler
    {
        private readonly InstructionList _instructions = new();
        private readonly LocalVariables _locals = new();

        // The labels of the lambda being compiled, and the scope of the code being compiled, which decides the labels a
        // goto may jump to. A lambda compiled in place has its own.
        private System.Collections.Generic.Dictionary<LabelTarget, LabelInfo> _treeLabels = new();
        private LabelScopeInfo _labelBlock = new(parent: null, LabelScopeKind.Lambda);

        // The local of the exception each enclosing catch took, innermost last, which a rethrow throws again.
        private readonly System.Collections.Generic.List<int> _exceptionsForRethrow = new();

        // The variables nested lambdas and quotes capture, whose locals hold a StrongBox from their definition, and
        // this lambda's own closure: the boxes of the enclosing frames' variables it captures, by position.
        private readonly System.Collections.Generic.HashSet<ParameterExpression> _captured;
        private readonly System.Collections.Generic.Dictionary<ParameterExpression, int> _closure = new();

        private LightCompiler(LambdaExpression lambda, System.Collections.Generic.List<ParameterExpression> closure)
        {
            _captured = ClosureVariableFinder.Captured(lambda);
            for (var index = 0; index < closure.Count; index++)
            {
                _closure.Add(closure[index], index);
            }
        }

        internal static Runtime.CompilerServices.ObjectArrayDelegateTarget Compile(
            LambdaExpression lambda)
        {
            ArgumentNullException.ThrowIfNull(lambda);
            return new LightLambda(CompileInterpreter(lambda, new()), lambda.Parameters.Count);
        }

        // A lambda's body, top-level or nested, with the closure it is given.
        private static Interpreter CompileInterpreter(
            LambdaExpression lambda,
            System.Collections.Generic.List<ParameterExpression> closure)
        {
            // The adapters stop at Func's and Action's 16 parameters.
            if (lambda.Parameters.Count > 16)
            {
                throw Unsupported();
            }
            var returnsValue = lambda.ReturnType != typeof(void);
            if (returnsValue && !ExpressionValidation.IsSupportedInterpreterValue(lambda.ReturnType))
            {
                throw Unsupported();
            }

            // The parameters are the first locals, in order, as the frame seeds them from the arguments; a captured
            // one's argument becomes the box its closures share.
            var compiler = new LightCompiler(lambda, closure);
            for (var index = 0; index < lambda.Parameters.Count; index++)
            {
                var parameter = lambda.Parameters[index];
                if (parameter.IsByRef ||
                    !ExpressionValidation.IsSupportedInterpreterValue(parameter.Type))
                {
                    throw Unsupported();
                }
                if (compiler._locals.Define(parameter).Index != index)
                {
                    throw new InvalidOperationException(
                        "The interpreted lambda parameter has an invalid local index.");
                }
                if (compiler._captured.Contains(parameter))
                {
                    compiler._instructions.Emit(new BoxLocalInstruction(index));
                }
            }

            compiler.Compile(lambda.Body, asVoid: !returnsValue);
            compiler.ValidateLabels();
            var instructions = compiler._instructions.ToArray(
                expectedStackDepth: returnsValue ? 1 : 0);
            return new Interpreter(instructions, compiler._locals.LocalCount, returnsValue);
        }

        internal BranchLabel MakeLabel() => _instructions.MakeLabel();

        private void Compile(Expression expression, bool asVoid)
        {
            var pushedLabelBlock = TryPushLabelBlock(expression);
            CompileNoLabelPush(expression, asVoid);
            if (pushedLabelBlock)
            {
                PopLabelBlock();
            }
        }

        private void CompileNoLabelPush(Expression expression, bool asVoid)
        {
            if (expression.Type != typeof(void))
            {
                ValidateValue(expression.Type);
            }

            switch (expression.NodeType)
            {
                case ExpressionType.Parameter:
                    CompileParameter((ParameterExpression)expression);
                    break;
                case ExpressionType.Constant:
                    CompileConstant((ConstantExpression)expression);
                    break;
                case ExpressionType.Default:
                    CompileDefault((DefaultExpression)expression);
                    break;
                case ExpressionType.MemberAccess:
                    CompileMember((MemberExpression)expression);
                    break;
                case ExpressionType.Call:
                    CompileMethodCall((MethodCallExpression)expression);
                    break;
                case ExpressionType.Add:
                case ExpressionType.AddChecked:
                case ExpressionType.Subtract:
                case ExpressionType.SubtractChecked:
                case ExpressionType.Multiply:
                case ExpressionType.MultiplyChecked:
                case ExpressionType.Divide:
                case ExpressionType.Modulo:
                case ExpressionType.And:
                case ExpressionType.Or:
                case ExpressionType.ExclusiveOr:
                case ExpressionType.LeftShift:
                case ExpressionType.RightShift:
                case ExpressionType.Power:
                    CompileBinaryOperator((BinaryExpression)expression);
                    break;
                case ExpressionType.GreaterThan:
                case ExpressionType.LessThan:
                case ExpressionType.GreaterThanOrEqual:
                case ExpressionType.LessThanOrEqual:
                    CompileComparison((BinaryExpression)expression);
                    break;
                case ExpressionType.Equal:
                case ExpressionType.NotEqual:
                    CompileEqual((BinaryExpression)expression);
                    break;
                case ExpressionType.AndAlso:
                case ExpressionType.OrElse:
                    CompileLogical((BinaryExpression)expression);
                    break;
                case ExpressionType.Coalesce:
                    CompileCoalesce((BinaryExpression)expression);
                    break;
                case ExpressionType.Negate:
                case ExpressionType.NegateChecked:
                case ExpressionType.UnaryPlus:
                case ExpressionType.Not:
                case ExpressionType.OnesComplement:
                case ExpressionType.Increment:
                case ExpressionType.Decrement:
                case ExpressionType.IsTrue:
                case ExpressionType.IsFalse:
                    CompileUnaryOperator((UnaryExpression)expression);
                    break;
                case ExpressionType.Convert:
                case ExpressionType.ConvertChecked:
                    CompileConvert((UnaryExpression)expression);
                    break;
                case ExpressionType.New:
                    CompileNew((NewExpression)expression);
                    break;
                case ExpressionType.MemberInit:
                    CompileMemberInit((MemberInitExpression)expression);
                    break;
                case ExpressionType.ListInit:
                    CompileListInit((ListInitExpression)expression);
                    break;
                case ExpressionType.TypeIs:
                case ExpressionType.TypeEqual:
                    CompileTypeTest((TypeBinaryExpression)expression);
                    break;
                case ExpressionType.TypeAs:
                    CompileTypeAs((UnaryExpression)expression);
                    break;
                case ExpressionType.Unbox:
                    CompileUnbox((UnaryExpression)expression);
                    break;
                case ExpressionType.Throw:
                    CompileThrow((UnaryExpression)expression, asVoid);
                    return;
                case ExpressionType.Label:
                    CompileLabel((LabelExpression)expression);
                    break;
                case ExpressionType.Goto:
                    CompileGoto((GotoExpression)expression);
                    break;
                case ExpressionType.Loop:
                    CompileLoop((LoopExpression)expression);
                    break;
                case ExpressionType.Switch:
                    CompileSwitch((SwitchExpression)expression, asVoid);
                    return;
                case ExpressionType.Try:
                    CompileTry((TryExpression)expression, asVoid);
                    return;
                case ExpressionType.ArrayLength:
                    Compile(((UnaryExpression)expression).Operand, asVoid: false);
                    _instructions.Emit(new ArrayLengthInstruction());
                    break;
                case ExpressionType.ArrayIndex:
                    CompileArrayIndex((BinaryExpression)expression);
                    break;
                case ExpressionType.Index:
                    CompileIndex((IndexExpression)expression);
                    break;
                case ExpressionType.NewArrayInit:
                case ExpressionType.NewArrayBounds:
                    CompileNewArray((NewArrayExpression)expression);
                    break;
                case ExpressionType.Assign:
                    CompileAssign((BinaryExpression)expression, asVoid);
                    return;
                case ExpressionType.Block:
                    CompileBlock((BlockExpression)expression, asVoid);
                    return;
                case ExpressionType.Conditional:
                    CompileConditional((ConditionalExpression)expression, asVoid);
                    return;
                case ExpressionType.Lambda:
                    CompileLambda((LambdaExpression)expression);
                    break;
                case ExpressionType.Quote:
                    CompileQuote((UnaryExpression)expression);
                    break;
                case ExpressionType.RuntimeVariables:
                    CompileRuntimeVariables((RuntimeVariablesExpression)expression);
                    break;
                case ExpressionType.DebugInfo:
                    // The interpreter has no debugger to give the sequence point to.
                    break;
                case ExpressionType.Invoke:
                    CompileInvoke((InvocationExpression)expression, asVoid);
                    return;
                default:
                    // Compound and increment/decrement assignments execute through their reduction; other node
                    // types are unsupported.
                    if (expression.CanReduce)
                    {
                        Compile(expression.ReduceAndCheck(), asVoid);
                        return;
                    }
                    throw Unsupported();
            }

            if (asVoid && expression.Type != typeof(void))
            {
                _instructions.EmitPop();
            }
        }

        private void CompileParameter(ParameterExpression expression)
        {
            ValidateValue(expression.Type);
            EmitLoadVariable(expression);
            EmitCopyHeldValue(expression.Type);
        }

        private void EmitCopyValueType(Type valueType)
        {
            if (MaybeMutableValueType(valueType))
            {
                // loading a value type on the stack has copy semantics unless
                // we are specifically loading the address of the object, so we
                // emit a copy here if we don't know the type is immutable.
                _instructions.Emit(new ValueTypeCopyInstruction());
            }
        }

        // NetWasm: a variable, a default or an unwrapped nullable is in a box only the interpreter holds, because a
        // conversion to or from an object copies. So only a member the tree runs can change it. A nullable is in its value's
        // box, which ToString, Equals and GetHashCode run on.
        private void EmitCopyHeldValue(Type valueType)
        {
            if (RuntimeMemberExecution.MembersMayChangeStructs())
            {
                EmitCopyValueType(ChangedInPlace(valueType));
            }
        }

        // NetWasm: a struct is held in a box whether it is a value, a nullable's value or an object, so boxing, unboxing
        // and unwrapping give it a box of its own, as compiled code copies it.
        private void EmitCopyBoxedValue(Type typeFrom, Type typeTo) =>
            EmitCopyValueType((typeTo.IsValueType ? typeTo : typeFrom).GetNonNullableType());

        // NetWasm: a decimal and a date are known not to change either, and a nullable's own members don't change it.
        private static bool MaybeMutableValueType(Type type) =>
            type.IsValueType && !type.IsNullable && !type.IsEnum && Type.GetTypeCode(type) == TypeCode.Object;

        // NetWasm: the type of what a member may change where a value of the type is held: a nullable's struct.
        private static Type ChangedInPlace(Type type) =>
            RuntimeMemberExecution.MembersMayChangeNullables() ? type.GetNonNullableType() : type;

        // The object a member is read, assigned or called on. A struct variable's own box stands for its address, so
        // the member changes the variable.
        private void CompileReceiver(Expression receiver)
        {
            if (receiver is ParameterExpression variable)
            {
                ValidateValue(variable.Type);
                EmitLoadVariable(variable);
                return;
            }
            // Unbox is the address of the value in the box.
            if (receiver is UnaryExpression { NodeType: ExpressionType.Unbox } unbox)
            {
                CompileUnboxedReceiver(unbox);
                return;
            }
            Compile(receiver, asVoid: false);
        }

        // A variable of this lambda, boxed when a nested lambda or quote captures it, or one its closure holds.
        private void EmitLoadVariable(ParameterExpression variable)
        {
            if (_locals.TryResolve(variable, out var index))
            {
                _instructions.Emit(_captured.Contains(variable)
                    ? new LoadBoxedLocalInstruction(index)
                    : new LoadLocalInstruction(index));
            }
            else if (_closure.TryGetValue(variable, out var closureIndex))
            {
                _instructions.Emit(new LoadClosureInstruction(closureIndex));
            }
            else
            {
                _locals.Resolve(variable);
            }
        }

        private void EmitStoreVariable(ParameterExpression variable, bool preservesValue)
        {
            if (_locals.TryResolve(variable, out var index))
            {
                if (_captured.Contains(variable))
                {
                    _instructions.Emit(new StoreBoxedLocalInstruction(index, preservesValue));
                }
                else if (preservesValue)
                {
                    _instructions.EmitAssignLocal(index);
                }
                else
                {
                    _instructions.EmitStoreLocal(index);
                }
            }
            else if (_closure.TryGetValue(variable, out var closureIndex))
            {
                _instructions.Emit(new StoreClosureInstruction(closureIndex, preservesValue));
            }
            else
            {
                _locals.Resolve(variable);
            }
        }

        // The box of a captured variable, for a nested lambda's closure or a quote.
        private QuotedVariable EmitLoadBox(ParameterExpression variable)
        {
            if (_locals.TryResolve(variable, out var index))
            {
                if (!_captured.Contains(variable))
                {
                    throw new InvalidOperationException("A captured interpreted variable is not boxed.");
                }
                _instructions.EmitLoadLocal(index);
                return new QuotedVariable(InClosure: false, index);
            }
            if (_closure.TryGetValue(variable, out var closureIndex))
            {
                _instructions.Emit(new LoadClosureBoxInstruction(closureIndex));
                return new QuotedVariable(InClosure: true, closureIndex);
            }
            _locals.Resolve(variable);
            throw new InvalidOperationException("A parameter expression is referenced outside its defining scope.");
        }

        // A receiver that a call or an assignment may change. A struct in a field or an array element is read into a box of
        // its own, so the box is stored back afterwards, by EmitStoreChange with what this returns: the locals that hold
        // the field's object or the array and its indexes, each evaluated once, and the box.
        private StructChange? CompileChangedReceiver(Expression receiver)
        {
            if (!RuntimeMemberExecution.MembersMayChangeStructs() || !MaybeMutableValueType(ChangedInPlace(receiver.Type)))
            {
                CompileReceiver(receiver);
                return null;
            }
            switch (receiver)
            {
                case MemberExpression { Member: FieldInfo { IsInitOnly: false, IsLiteral: false } field } member:
                    ValidateValue(field.FieldType);
                    if (field.IsStatic != (member.Expression is null))
                    {
                        throw Unsupported();
                    }
                    StructChange? ownerChange = null;
                    LocalDefinition[] owner = [];
                    if (member.Expression is not null)
                    {
                        ownerChange = CompileChangedReceiver(member.Expression);
                        owner = [KeepInLocal()];
                    }
                    _instructions.EmitLoadField(field);
                    return new StructChange(owner, KeepInLocal(), field, ownerChange);
                case IndexExpression { Indexer: null } element:
                    return CompileChangedElement(element.Object!, element.Arguments);
                case BinaryExpression { NodeType: ExpressionType.ArrayIndex } element:
                    return CompileChangedElement(element.Left, [element.Right]);
                default:
                    if (ArrayGetMethod.IsUsed && receiver is MethodCallExpression { Method: ArrayGetMethod } read)
                    {
                        return CompileChangedElement(read.Object!, read.Arguments);
                    }
                    CompileReceiver(receiver);
                    return null;
            }
        }

        // What a method or a getter is called on. A nullable's own members change nothing, and an argument may give the field
        // it is in another value; Object's methods run on the struct in it.
        private StructChange? CompileCalledReceiver(Expression receiver, MethodInfo method)
        {
            if (RuntimeMemberExecution.MembersMayChangeNullables() && receiver.Type.IsNullable && method.DeclaringType != typeof(object))
            {
                CompileReceiver(receiver);
                return null;
            }
            return CompileChangedReceiver(receiver);
        }

        private StructChange CompileChangedElement(
            Expression array,
            System.Collections.Generic.IReadOnlyList<Expression> indexes)
        {
            var address = new LocalDefinition[indexes.Count + 1];
            Compile(array, asVoid: false);
            address[0] = KeepInLocal();
            for (var index = 0; index < indexes.Count; index++)
            {
                Compile(indexes[index], asVoid: false);
                address[index + 1] = KeepInLocal();
            }
            _instructions.Emit(new ArrayGetInstruction(indexes.Count));
            return new StructChange(address, KeepInLocal(), field: null, ownerChange: null);
        }

        // The value on the stack stays there and in a new local.
        private LocalDefinition KeepInLocal()
        {
            var local = _locals.Define(Expression.Variable(typeof(object)));
            _instructions.EmitAssignLocal(local.Index);
            return local;
        }

        private void EmitStoreChange(StructChange? change)
        {
            for (; change is not null; change = change.OwnerChange)
            {
                foreach (var part in change.Address)
                {
                    _instructions.EmitLoadLocal(part.Index);
                }
                _instructions.EmitLoadLocal(change.Box.Index);
                _instructions.Emit(change.Field is { } field
                    ? new StoreFieldInstruction(field, preservesValue: false)
                    : new ArraySetInstruction(change.Address.Length - 1, preservesValue: false));
                _locals.Undefine(change.Box);
                for (var index = change.Address.Length - 1; index >= 0; index--)
                {
                    _locals.Undefine(change.Address[index]);
                }
            }
        }

        private sealed class StructChange(
            LocalDefinition[] address,
            LocalDefinition box,
            FieldInfo? field,
            StructChange? ownerChange)
        {
            internal LocalDefinition[] Address { get; } = address;

            internal LocalDefinition Box { get; } = box;

            internal FieldInfo? Field { get; } = field;

            internal StructChange? OwnerChange { get; } = ownerChange;
        }

        private void CompileConstant(ConstantExpression expression)
        {
            ValidateValue(expression.Type);
            _instructions.EmitLoad(expression.Value);
            // NetWasm: code outside the tree may hold the constant's box and change the struct in it. The question comes first: the
            // compiler answers it, and the test of the type goes with it where no such box reaches a constant.
            if (RuntimeMemberExecution.IsChangeableStruct(expression.Value) &&
                MaybeMutableValueType(expression.Type.GetNonNullableType()))
            {
                _instructions.Emit(new ValueTypeCopyInstruction());
            }
        }

        private void CompileDefault(DefaultExpression expression)
        {
            if (expression.Type == typeof(void))
            {
                return;
            }
            ValidateValue(expression.Type);
            _instructions.EmitLoad(GetDefaultValue(expression.Type));
            EmitCopyHeldValue(expression.Type);
        }

        // A field, or a property's getter, of an object or a struct (on its box), or static, or of a nullable.
        private void CompileMember(MemberExpression expression)
        {
            ValidateValue(expression.Type);
            var receiver = expression.Expression;
            switch (expression.Member)
            {
                case FieldInfo field when !field.IsLiteral && field.IsStatic == (receiver is null):
                    if (receiver is not null)
                    {
                        CompileReceiver(receiver);
                    }
                    _instructions.EmitLoadField(field);
                    if (field.FieldType != expression.Type)
                    {
                        // NetWasm: a quoted variable, whose own box the field holds.
                        EmitCopyHeldValue(expression.Type);
                    }
                    return;
                case PropertyInfo property:
                    var getter = property.GetGetMethod(nonPublic: true);
                    if (getter is not null && getter.IsStatic == (receiver is null) &&
                        getter.GetParameters().Length == 0 &&
                        getter.IsExpressionExecutable)
                    {
                        var change = receiver is null ? null : CompileCalledReceiver(receiver, getter);
                        _instructions.EmitCall(getter, argumentCount: 0);
                        EmitStoreChange(change);
                        return;
                    }
                    break;
            }
            throw Unsupported();
        }

        private void CompileMethodCall(MethodCallExpression expression)
        {
            var method = expression.Method;
            var parameters = method.GetParameters();
            var returnsVoid = method.ReturnType == typeof(void);
            if (!method.IsExpressionExecutable ||
                !returnsVoid && !ExpressionValidation.IsSupportedInterpreterValue(method.ReturnType) ||
                parameters.Length != expression.Arguments.Count)
            {
                throw Unsupported();
            }
            for (var index = 0; index < parameters.Length; index++)
            {
                var parameterType = parameters[index].ParameterType;
                if (!IsSupportedMethodParameter(parameterType))
                {
                    throw Unsupported();
                }
            }

            if (method.IsStatic)
            {
                if (expression.Object is not null)
                {
                    throw Unsupported();
                }
            }
            else if (expression.Object is null)
            {
                throw Unsupported();
            }

            StructChange? change = null;
            if (expression.Object is not null)
            {
                change = CompileCalledReceiver(expression.Object, method);
            }
            foreach (var argument in expression.Arguments)
            {
                Compile(argument, asVoid: false);
            }
            if (expression.Object is { Type.IsNullable: true } && method.DeclaringType == typeof(object))
            {
                _instructions.Emit(new NullableObjectCallInstruction(
                    method, new CallInstruction(method, parameters.Length, producesValue: true)));
            }
            else
            {
                _instructions.EmitCall(method, parameters.Length, producesValue: !returnsVoid);
            }
            EmitStoreChange(change);
        }

        private void CompileBinaryOperator(BinaryExpression expression)
        {
            if (TryCompileDecimalBinary(expression))
            {
                return;
            }
            if (expression.Method is not null)
            {
                CompileOperatorCall(expression, expression.Method, expression.IsLifted, expression.Left, expression.Right);
                return;
            }
            Type operandType = expression.Left.Type.GetNonNullableType();
            bool admitted = expression.NodeType switch
            {
                ExpressionType.And or ExpressionType.Or or ExpressionType.ExclusiveOr =>
                    expression.Left.Type == expression.Right.Type && expression.Left.Type.IsIntegerOrBool(),
                ExpressionType.LeftShift or ExpressionType.RightShift =>
                    expression.Left.Type.IsInteger() && expression.Right.Type.GetNonNullableType() == typeof(int),
                // Power always carries Math.Pow or a user-defined method.
                ExpressionType.Power => false,
                _ => expression.Left.Type == expression.Right.Type && expression.Left.Type.IsArithmetic(),
            };
            if (!admitted)
            {
                throw Unsupported();
            }
            Compile(expression.Left, asVoid: false);
            Compile(expression.Right, asVoid: false);
            _instructions.EmitBinaryOperator(expression.NodeType, operandType);
        }

        private void CompileComparison(BinaryExpression expression)
        {
            if (TryCompileDecimalBinary(expression))
            {
                return;
            }
            if (expression.Method is not null)
            {
                CompileOperatorCall(expression, expression.Method, expression.IsLifted, expression.Left, expression.Right);
                return;
            }
            if (expression.Left.Type != expression.Right.Type ||
                !expression.Left.Type.IsNumeric())
            {
                throw Unsupported();
            }
            Compile(expression.Left, asVoid: false);
            Compile(expression.Right, asVoid: false);
            _instructions.EmitComparison(
                expression.Left.Type.GetNonNullableType(),
                expression.NodeType switch
                {
                    ExpressionType.LessThan => NumericComparison.LessThan,
                    ExpressionType.GreaterThan => NumericComparison.GreaterThan,
                    ExpressionType.LessThanOrEqual => NumericComparison.LessThanOrEqual,
                    _ => NumericComparison.GreaterThanOrEqual,
                },
                expression.IsLiftedToNull);
        }

        private void CompileEqual(BinaryExpression expression)
        {
            if (TryCompileDecimalBinary(expression))
            {
                return;
            }
            if (expression.Method is not null)
            {
                CompileOperatorCall(expression, expression.Method, expression.IsLifted, expression.Left, expression.Right);
                return;
            }
            // Operands of two types are two references, or a nullable and a null constant.
            if (!ExpressionValidation.IsSupportedInterpreterValue(expression.Left.Type) ||
                !ExpressionValidation.IsSupportedInterpreterValue(expression.Right.Type))
            {
                throw Unsupported();
            }
            Compile(expression.Left, asVoid: false);
            Compile(expression.Right, asVoid: false);
            _instructions.EmitEqual(
                expression.Left.Type,
                expression.IsLiftedToNull,
                expression.NodeType == ExpressionType.NotEqual,
                expression.ComparesStringValues);
        }

        private void CompileLogical(BinaryExpression expression)
        {
            var isAndAlso = expression.NodeType == ExpressionType.AndAlso;
            if (expression.Method is { } method)
            {
                CompileOperatorLogical(expression, method, isAndAlso);
                return;
            }
            if (!expression.Left.Type.IsBool() || expression.Left.Type != expression.Right.Type)
            {
                throw Unsupported();
            }
            if (expression.Left.Type.IsNullable)
            {
                CompileLiftedLogical(expression, isAndAlso);
                return;
            }

            // AndAlso skips the right operand when the left is false, OrElse when it is true.
            var shortCircuitLabel = _instructions.MakeLabel();
            var endLabel = _instructions.MakeLabel();
            Compile(expression.Left, asVoid: false);
            EmitShortCircuitBranch(shortCircuitLabel, isAndAlso);
            Compile(expression.Right, asVoid: false);
            _instructions.EmitBranch(endLabel, preservesValue: true);
            _instructions.MarkLabel(shortCircuitLabel);
            _instructions.EmitLoad(!isAndAlso);
            _instructions.MarkLabel(endLabel);
        }

        private void EmitShortCircuitBranch(BranchLabel label, bool isAndAlso)
        {
            if (isAndAlso)
            {
                _instructions.EmitBranchFalse(label);
            }
            else
            {
                _instructions.EmitBranchTrue(label);
            }
        }

        // && and || of a type with its own true and false operators: the left operand is the result when AndAlso finds it
        // false or OrElse true, and otherwise the type's & or | of both. Lifted, a null operand is the result.
        private void CompileOperatorLogical(BinaryExpression expression, MethodInfo method, bool isAndAlso)
        {
            var decides = ConditionalLogicOperators.Find(method.DeclaringType!, isTrue: !isAndAlso) ?? throw Unsupported();
            if (!decides.IsExpressionExecutable || !method.IsExpressionExecutable)
            {
                throw Unsupported();
            }
            var isLifted = expression.IsLifted;
            var returnLeft = _instructions.MakeLabel();
            var returnRight = _instructions.MakeLabel();
            var end = _instructions.MakeLabel();
            var left = _locals.Define(Expression.Variable(expression.Left.Type));
            Compile(expression.Left, asVoid: false);
            _instructions.EmitStoreLocal(left.Index);
            if (isLifted)
            {
                _instructions.EmitLoadLocal(left.Index);
                _instructions.EmitBranchNull(returnLeft);
            }
            _instructions.EmitLoadLocal(left.Index);
            _instructions.EmitCall(decides, argumentCount: 1);
            _instructions.EmitBranchTrue(returnLeft);

            var right = _locals.Define(Expression.Variable(expression.Right.Type));
            Compile(expression.Right, asVoid: false);
            _instructions.EmitStoreLocal(right.Index);
            if (isLifted)
            {
                _instructions.EmitLoadLocal(right.Index);
                _instructions.EmitBranchNull(returnRight);
            }
            _instructions.EmitLoadLocal(left.Index);
            _instructions.EmitLoadLocal(right.Index);
            _instructions.EmitCall(method, argumentCount: 2);
            _instructions.EmitBranch(end, preservesValue: true);

            _instructions.MarkLabel(returnRight);
            _instructions.EmitLoadLocal(right.Index);
            _instructions.EmitBranch(end, preservesValue: true);

            _instructions.MarkLabel(returnLeft);
            _instructions.EmitLoadLocal(left.Index);
            _instructions.MarkLabel(end);
            _locals.Undefine(right);
            _locals.Undefine(left);
        }

        // The three-valued logic of bool?: an operand that decides the result alone (false for AndAlso, true for OrElse)
        // gives it whatever the other is, and is the only one that skips the right operand; otherwise a null gives null.
        private void CompileLiftedLogical(BinaryExpression expression, bool isAndAlso)
        {
            var computeRight = _instructions.MakeLabel();
            var returnShortCircuit = _instructions.MakeLabel();
            var returnNull = _instructions.MakeLabel();
            var returnValue = _instructions.MakeLabel();
            var left = _locals.Define(Expression.Variable(expression.Left.Type));
            Compile(expression.Left, asVoid: false);
            _instructions.EmitStoreLocal(left.Index);
            _instructions.EmitLoadLocal(left.Index);
            _instructions.EmitBranchNull(computeRight);
            _instructions.EmitLoadLocal(left.Index);
            EmitShortCircuitBranch(returnShortCircuit, isAndAlso);

            _instructions.MarkLabel(computeRight);
            var right = _locals.Define(Expression.Variable(expression.Right.Type));
            Compile(expression.Right, asVoid: false);
            _instructions.EmitStoreLocal(right.Index);
            _instructions.EmitLoadLocal(right.Index);
            _instructions.EmitBranchNull(returnNull);
            _instructions.EmitLoadLocal(right.Index);
            EmitShortCircuitBranch(returnShortCircuit, isAndAlso);

            // The right operand decides nothing, so the left's null does.
            _instructions.EmitLoadLocal(left.Index);
            _instructions.EmitBranchNull(returnNull);
            _instructions.EmitLoad(isAndAlso);
            _instructions.EmitBranch(returnValue, preservesValue: true);

            _instructions.MarkLabel(returnShortCircuit);
            _instructions.EmitLoad(!isAndAlso);
            _instructions.EmitBranch(returnValue, preservesValue: true);

            _instructions.MarkLabel(returnNull);
            _instructions.EmitLoad(null);
            _instructions.MarkLabel(returnValue);
            _locals.Undefine(right);
            _locals.Undefine(left);
        }

        private void CompileCoalesce(BinaryExpression expression)
        {
            Type leftType = expression.Left.Type;
            // A reference needs no conversion, as the interpreter holds every value as an object, and a non-nullable
            // value type can't be on the left; a nullable may have an implicit numeric conversion to the result.
            var hasImplicitConversion = expression.Conversion is null && leftType.IsNullable &&
                expression.Type != (expression.Type.IsNullable ? leftType : leftType.GetNonNullableType());

            var leftNotNull = _instructions.MakeLabel();
            Compile(expression.Left, asVoid: false);
            _instructions.EmitCoalescingBranch(leftNotNull);
            Compile(expression.Right, asVoid: false);
            if (expression.Conversion is null && !hasImplicitConversion)
            {
                // The right operand may widen to the left's type.
                if (expression.Right.Type.IsValueType && expression.Right.Type != expression.Type)
                {
                    CompileWidening(expression.Right.Type, expression.Type);
                }
                _instructions.MarkLabel(leftNotNull);
                EmitCopyHeldValue(expression.Type);
                return;
            }

            // The right operand skips the left's conversion.
            var end = _instructions.MakeLabel();
            _instructions.EmitBranch(end, preservesValue: true);
            // The left operand is on the stack there again.
            _instructions.Emit(new StackBalanceInstruction(consumed: 0, produced: 1));
            _instructions.MarkLabel(leftNotNull);
            if (expression.Conversion is { } conversion)
            {
                EmitCopyHeldValue(conversion.Parameters[0].Type);
                CompileInlinedLambda(conversion, asVoid: false);
            }
            else
            {
                CompileWidening(leftType.GetNonNullableType(), expression.Type);
            }
            _instructions.MarkLabel(end);
        }

        // A coalesce's implicit numeric conversion. Only here does a conversion to decimal have no method.
        private void CompileWidening(Type typeFrom, Type typeTo)
        {
            var from = typeFrom.GetNonNullableType();
            if (typeTo.GetNonNullableType() == typeof(decimal) && from != typeof(decimal))
            {
                _instructions.Emit(new NumberToDecimalInstruction(Type.GetTypeCode(from), typeTo.IsNullable));
                return;
            }
            CompileConvertToType(typeFrom, typeTo, isChecked: true);
        }

        private void CompileUnaryOperator(UnaryExpression expression)
        {
            if (expression.Method is DecimalOperatorMethod decimalOperator)
            {
                Compile(expression.Operand, asVoid: false);
                _instructions.Emit(new DecimalUnaryInstruction(decimalOperator.Kind));
                return;
            }
            if (expression.Method is not null)
            {
                CompileOperatorCall(expression, expression.Method, expression.IsLifted, expression.Operand);
                return;
            }
            Type operand = expression.Operand.Type;
            bool admitted = expression.NodeType switch
            {
                ExpressionType.Negate or ExpressionType.NegateChecked =>
                    operand.IsArithmetic() && !operand.IsUnsignedInt(),
                ExpressionType.UnaryPlus or ExpressionType.Increment or ExpressionType.Decrement =>
                    operand.IsArithmetic(),
                ExpressionType.Not => operand.IsIntegerOrBool(),
                ExpressionType.OnesComplement => operand.IsInteger(),
                _ => operand.IsBool(),
            };
            if (!admitted)
            {
                throw Unsupported();
            }
            Compile(expression.Operand, asVoid: false);
            if (expression.NodeType != ExpressionType.UnaryPlus)
            {
                _instructions.EmitUnaryOperator(expression.NodeType, operand.GetNonNullableType());
            }
        }

        // A user-defined operator, or one supplied as a MethodInfo, runs as a call when it is not
        // lifted and the member execution plan admits it.
        // A lifted operator takes its nullable operands' values; when one is null, the node's lifted result stands
        // in for the call (LiftedCallInstruction).
        private void CompileOperatorCall(Expression node, MethodInfo method, bool isLifted, params Expression[] operands)
        {
            var parameters = method.GetParameters();
            if (!method.IsStatic ||
                !method.IsExpressionExecutable ||
                parameters.Length != operands.Length ||
                !(isLifted || TypeUtils.AreReferenceAssignable(node.Type, method.ReturnType)) ||
                !ExpressionValidation.IsSupportedInterpreterValue(method.ReturnType))
            {
                throw Unsupported();
            }
            for (var index = 0; index < parameters.Length; index++)
            {
                var operandType = isLifted ? operands[index].Type.GetNonNullableType() : operands[index].Type;
                if (!IsSupportedMethodParameter(parameters[index].ParameterType) ||
                    !TypeUtils.AreReferenceAssignable(parameters[index].ParameterType, operandType))
                {
                    throw Unsupported();
                }
            }
            foreach (var operand in operands)
            {
                Compile(operand, asVoid: false);
            }
            var call = new CallInstruction(method, operands.Length, producesValue: true);
            _instructions.Emit(isLifted ? new LiftedCallInstruction(call, LiftedCallInstruction.NullResultOf(node)) : call);
        }

        // New runs its constructor on a new object, or on a struct's box; New(Type) of a struct is its default.
        private void CompileNew(NewExpression expression)
        {
            ValidateValue(expression.Type);
            if (expression.Constructor is not { } constructor)
            {
                if (expression.Arguments.Count != 0 || !expression.Type.IsValueType)
                {
                    throw Unsupported();
                }
                _instructions.Emit(new NewDefaultValueInstruction(expression.Type));
                return;
            }
            var parameters = constructor.GetParameters();
            if (!constructor.IsExpressionExecutable || parameters.Length != expression.Arguments.Count)
            {
                throw Unsupported();
            }
            foreach (var parameter in parameters)
            {
                if (!IsSupportedMethodParameter(parameter.ParameterType))
                {
                    throw Unsupported();
                }
            }
            foreach (var argument in expression.Arguments)
            {
                Compile(argument, asVoid: false);
            }
            _instructions.EmitCall(constructor, parameters.Length);
        }

        // TypeIs and TypeEqual test the value's runtime type against the type table.
        private void CompileTypeTest(TypeBinaryExpression expression)
        {
            Compile(expression.Expression, asVoid: false);
            _instructions.Emit(expression.NodeType == ExpressionType.TypeIs
                ? new TypeIsInstruction(expression.TypeOperand)
                : new TypeEqualInstruction(expression.TypeOperand));
        }

        private void CompileTypeAs(UnaryExpression expression)
        {
            Compile(expression.Operand, asVoid: false);
            _instructions.Emit(new TypeAsInstruction(expression.Type));
            EmitCopyBoxedValue(expression.Operand.Type, expression.Type);
        }

        // Unbox reads a boxed value as its value type; the interpreter already holds it boxed, so only the type is
        // checked.
        private void CompileUnbox(UnaryExpression expression)
        {
            CompileUnboxedReceiver(expression);
            EmitCopyBoxedValue(expression.Operand.Type, expression.Type);
        }

        private void CompileUnboxedReceiver(UnaryExpression expression)
        {
            Compile(expression.Operand, asVoid: false);
            _instructions.Emit(new CastInstruction(expression.Type));
        }

        // Throw: the exception, then nothing, though a throw typed as a value keeps the stack's shape.
        private void CompileThrow(UnaryExpression expression, bool asVoid)
        {
            if (expression.Operand is null)
            {
                CheckRethrow();
                _instructions.Emit(new RethrowInstruction(_exceptionsForRethrow[^1]));
            }
            else
            {
                Compile(expression.Operand, asVoid: false);
                _instructions.Emit(new ThrowInstruction());
            }
            if (!asVoid && expression.Type != typeof(void))
            {
                _instructions.EmitLoad(null);
            }
        }

        private void CompileLabel(LabelExpression expression)
        {
            // If we're an immediate child of a block, our label will already
            // be defined. If not, we need to define our own block so this
            // label isn't exposed except to its own child expression.
            LabelInfo? label = null;
            if (_labelBlock.Kind == LabelScopeKind.Block)
            {
                _labelBlock.TryGetLabelInfo(expression.Target, out label);

                // We're in a block but didn't find our label, try switch
                if (label is null && _labelBlock.Parent!.Kind == LabelScopeKind.Switch)
                {
                    _labelBlock.Parent.TryGetLabelInfo(expression.Target, out label);
                }
            }
            label ??= DefineLabel(expression.Target);

            // A typed label's value is on the stack at its mark: its default, or what a goto carries.
            if (expression.DefaultValue is not null)
            {
                Compile(expression.DefaultValue, asVoid: expression.Target.Type == typeof(void));
            }
            _instructions.MarkLabel(label.GetLabel(this));
        }

        private void CompileGoto(GotoExpression expression)
        {
            var labelInfo = ReferenceLabel(expression.Target);
            var hasValue = expression.Value is not null && expression.Value.Type != typeof(void);
            if (expression.Value is not null)
            {
                Compile(expression.Value, asVoid: false);
            }
            _instructions.EmitGoto(
                labelInfo.GetLabel(this),
                hasResult: expression.Type != typeof(void),
                hasValue,
                labelTargetGetsValue: expression.Target.Type != typeof(void));
        }

        // A loop runs its body until a goto leaves it: Continue returns to the start, Break to after the loop, whose
        // value a typed break label carries.
        private void CompileLoop(LoopExpression expression)
        {
            PushLabelBlock(LabelScopeKind.Statement);
            var breakLabel = DefineLabel(expression.BreakLabel);
            var continueLabel = DefineLabel(expression.ContinueLabel);
            _instructions.MarkLabel(continueLabel.GetLabel(this));
            Compile(expression.Body, asVoid: true);
            _instructions.EmitBranch(continueLabel.GetLabel(this), preservesValue: false);
            if (expression.Type != typeof(void))
            {
                // Only a break gets past the branch, with the loop's value.
                _instructions.Emit(new StackBalanceInstruction(consumed: 0, produced: 1));
            }
            _instructions.MarkLabel(breakLabel.GetLabel(this));
            PopLabelBlock();
        }

        private void PushLabelBlock(LabelScopeKind kind) => _labelBlock = new LabelScopeInfo(_labelBlock, kind);

        private void PopLabelBlock() => _labelBlock = _labelBlock.Parent!;

        private LabelInfo EnsureLabel(LabelTarget node)
        {
            if (!_treeLabels.TryGetValue(node, out var result))
            {
                _treeLabels[node] = result = new LabelInfo(node);
            }
            return result;
        }

        private LabelInfo ReferenceLabel(LabelTarget node)
        {
            var result = EnsureLabel(node);
            result.Reference(_labelBlock);
            return result;
        }

        private LabelInfo DefineLabel(LabelTarget? node)
        {
            if (node is null)
            {
                return new LabelInfo(null);
            }
            var result = EnsureLabel(node);
            result.Define(_labelBlock);
            return result;
        }

        private void ValidateLabels()
        {
            foreach (var label in _treeLabels.Values)
            {
                label.ValidateFinish();
            }
        }

        private bool TryPushLabelBlock(Expression node)
        {
            // Anything that is "statement-like" -- e.g. has no associated
            // stack state can be jumped into, with the exception of try-blocks
            // We indicate this by a "Block"
            //
            // Otherwise, we push an "Expression" to indicate that it can't be
            // jumped into
            switch (node.NodeType)
            {
                default:
                    if (_labelBlock.Kind != LabelScopeKind.Expression)
                    {
                        PushLabelBlock(LabelScopeKind.Expression);
                        return true;
                    }
                    return false;
                case ExpressionType.Label:
                    // LabelExpression is a bit special, if it's directly in a
                    // block it becomes associate with the block's scope. Same
                    // thing if it's in a switch case body.
                    if (_labelBlock.Kind == LabelScopeKind.Block)
                    {
                        var label = ((LabelExpression)node).Target;
                        if (_labelBlock.ContainsTarget(label))
                        {
                            return false;
                        }
                        if (_labelBlock.Parent!.Kind == LabelScopeKind.Switch &&
                            _labelBlock.Parent.ContainsTarget(label))
                        {
                            return false;
                        }
                    }
                    PushLabelBlock(LabelScopeKind.Statement);
                    return true;
                case ExpressionType.Block:
                    PushLabelBlock(LabelScopeKind.Block);
                    // Labels defined immediately in the block are valid for
                    // the whole block.
                    if (_labelBlock.Parent!.Kind != LabelScopeKind.Switch)
                    {
                        DefineBlockLabels(node);
                    }
                    return true;
                case ExpressionType.Switch:
                    PushLabelBlock(LabelScopeKind.Switch);
                    // Define labels inside of the switch cases so they are in
                    // scope for the whole switch. This allows "goto case" and
                    // "goto default" to be considered as local jumps.
                    var @switch = (SwitchExpression)node;
                    foreach (var switchCase in @switch.Cases)
                    {
                        DefineBlockLabels(switchCase.Body);
                    }
                    DefineBlockLabels(@switch.DefaultBody);
                    return true;

                // Remove this when Convert(Void) goes away.
                case ExpressionType.Convert:
                    if (node.Type != typeof(void))
                    {
                        // treat it as an expression
                        goto default;
                    }
                    PushLabelBlock(LabelScopeKind.Statement);
                    return true;

                case ExpressionType.Conditional:
                case ExpressionType.Loop:
                case ExpressionType.Goto:
                    PushLabelBlock(LabelScopeKind.Statement);
                    return true;
            }
        }

        private void DefineBlockLabels(Expression? node)
        {
            if (node is not BlockExpression block)
            {
                return;
            }
            foreach (var expression in block.Expressions)
            {
                if (expression is LabelExpression label)
                {
                    DefineLabel(label.Target);
                }
            }
        }

        private void CheckRethrow()
        {
            // Rethrow is only valid inside a catch.
            for (LabelScopeInfo? scope = _labelBlock; scope is not null; scope = scope.Parent)
            {
                if (scope.Kind == LabelScopeKind.Catch)
                {
                    return;
                }
                if (scope.Kind == LabelScopeKind.Finally)
                {
                    // Rethrow from inside finally is not verifiable
                    break;
                }
            }
            throw Error.RethrowRequiresCatch();
        }

        private void CheckTry()
        {
            // Try inside a filter is not verifiable
            for (LabelScopeInfo? scope = _labelBlock; scope is not null; scope = scope.Parent)
            {
                if (scope.Kind == LabelScopeKind.Filter)
                {
                    throw Error.TryNotAllowedInFilter();
                }
            }
        }

        // A switch tests its value against each case's test values in order, through the comparison method or the
        // values' equality, and runs the first matching case's body or else the default body.
        private void CompileSwitch(SwitchExpression expression, bool asVoid)
        {
            var hasValue = !asVoid && expression.Type != typeof(void);
            var switchValue = Expression.Variable(expression.SwitchValue.Type);
            var valueDefinition = _locals.Define(switchValue);
            try
            {
                Compile(expression.SwitchValue, asVoid: false);
                _instructions.EmitStoreLocal(valueDefinition.Index);
                var caseLabels = new BranchLabel[expression.Cases.Count];
                for (var index = 0; index < expression.Cases.Count; index++)
                {
                    caseLabels[index] = _instructions.MakeLabel();
                    foreach (var test in expression.Cases[index].TestValues)
                    {
                        _instructions.EmitLoadLocal(valueDefinition.Index);
                        Compile(test, asVoid: false);
                        if (expression.Comparison is { } comparison)
                        {
                            if (!comparison.IsStatic || !comparison.IsExpressionExecutable)
                            {
                                throw Unsupported();
                            }
                            _instructions.EmitCall(comparison, argumentCount: 2);
                        }
                        else if (expression.SwitchValue.Type.GetNonNullableType() is var type &&
                            (type == typeof(float) || type == typeof(double)))
                        {
                            _instructions.EmitEqual(expression.SwitchValue.Type, liftedToNull: false, notEqual: false, comparesStringValues: false);
                        }
                        else
                        {
                            _instructions.Emit(new ValueEqualsInstruction());
                        }
                        _instructions.EmitBranchTrue(caseLabels[index]);
                    }
                }
                var defaultLabel = _instructions.MakeLabel();
                var endLabel = _instructions.MakeLabel();
                _instructions.EmitBranch(defaultLabel, preservesValue: false);
                for (var index = 0; index < expression.Cases.Count; index++)
                {
                    _instructions.MarkLabel(caseLabels[index]);
                    Compile(expression.Cases[index].Body, asVoid: !hasValue);
                    _instructions.EmitBranch(endLabel, preservesValue: hasValue);
                }
                _instructions.MarkLabel(defaultLabel);
                if (expression.DefaultBody is not null)
                {
                    Compile(expression.DefaultBody, asVoid: !hasValue);
                }
                _instructions.MarkLabel(endLabel);
            }
            finally
            {
                _locals.Undefine(valueDefinition);
            }
        }

        private void CompileTry(TryExpression expression, bool asVoid)
        {
            CheckTry();
            var hasValue = !asVoid && expression.Type != typeof(void);
            if (expression.Fault is not null)
            {
                CompileTryFault(expression, hasValue);
                return;
            }

            var end = _instructions.MakeLabel();
            var gotoEnd = _instructions.MakeLabel();
            var tryStart = _instructions.Count;
            var startOfFinally = _instructions.MakeLabel();
            var enterTry = new EnterTryCatchFinallyInstruction(
                _instructions.EnsureLabelIndex(startOfFinally), hasFinally: expression.Finally is not null);
            _instructions.Emit(enterTry, continuations: expression.Finally is not null ? 1 : 0);

            PushLabelBlock(LabelScopeKind.Try);
            Compile(expression.Body, asVoid: !hasValue);
            var tryEnd = _instructions.Count;

            // The handlers jump here, with the result on the stack.
            _instructions.MarkLabel(gotoEnd);
            _instructions.EmitGoto(end, hasValue, hasValue, hasValue);

            var handlers = new ExceptionHandler[expression.Handlers.Count];
            for (var index = 0; index < handlers.Length; index++)
            {
                handlers[index] = CompileCatch(expression.Handlers[index], gotoEnd, hasValue);
            }

            var finallyStart = TryCatchFinallyHandler.NoFinally;
            _instructions.MarkLabel(startOfFinally);
            if (expression.Finally is not null)
            {
                PushLabelBlock(LabelScopeKind.Finally);
                finallyStart = _instructions.Count;
                _instructions.Emit(
                    new EnterFinallyInstruction(_instructions.EnsureLabelIndex(startOfFinally)), continuations: -1);
                Compile(expression.Finally, asVoid: true);
                _instructions.Emit(new LeaveFinallyInstruction());
                PopLabelBlock();
            }
            enterTry.SetTryHandler(new TryCatchFinallyHandler(
                tryStart, tryEnd, gotoEnd.TargetIndex, finallyStart, _instructions.Count, handlers));
            _instructions.MarkLabel(end);
            PopLabelBlock();
        }

        private ExceptionHandler CompileCatch(CatchBlock handler, BranchLabel gotoEnd, bool hasValue)
        {
            var variable = handler.Variable ?? Expression.Variable(handler.Test);
            var reservedFrom = handler.Filter is null ? (int?)null : _locals.Reserve();
            var exceptionLocal = _locals.Define(Expression.Variable(typeof(Exception)));
            var variableLocal = _locals.Define(variable);
            ExceptionFilter? filter = null;
            if (handler.Filter is not null)
            {
                PushLabelBlock(LabelScopeKind.Filter);
                _instructions.Emit(new StackBalanceInstruction(consumed: 0, produced: 1));
                var filterLabel = _instructions.MarkRuntimeLabel();
                var filterStart = _instructions.Count;
                EmitStoreException(variable, variableLocal);
                Compile(handler.Filter, asVoid: false);
                // The variable's own local, which is its box when it is captured: the handler shares the box.
                _instructions.EmitLoadLocal(variableLocal.Index);
                filter = new ExceptionFilter(filterLabel, filterStart, _instructions.Count);
                _instructions.Emit(new StackBalanceInstruction(consumed: 2, produced: 0));
                PopLabelBlock();
            }

            PushLabelBlock(LabelScopeKind.Catch);
            _exceptionsForRethrow.Add(exceptionLocal.Index);
            _instructions.Emit(new StackBalanceInstruction(consumed: hasValue ? 1 : 0, produced: 1));
            var handlerLabel = _instructions.MarkRuntimeLabel();
            var handlerStart = _instructions.Count;
            if (filter is null)
            {
                EmitStoreException(variable, variableLocal);
            }
            else
            {
                _instructions.EmitStoreLocal(variableLocal.Index);
            }
            Compile(handler.Body, asVoid: !hasValue);
            _exceptionsForRethrow.RemoveAt(_exceptionsForRethrow.Count - 1);
            _instructions.Emit(new LeaveExceptionHandlerInstruction(_instructions.EnsureLabelIndex(gotoEnd), hasValue));
            PopLabelBlock();

            _locals.Undefine(variableLocal);
            _locals.Undefine(exceptionLocal);
            if (reservedFrom is { } reserved)
            {
                _locals.Restore(reserved);
            }
            return new ExceptionHandler(
                handlerLabel, handlerStart, _instructions.Count, handler.Test, exceptionLocal.Index, filter);
        }

        // The exception on the stack becomes the catch variable's value, in a new box when it is captured.
        private void EmitStoreException(ParameterExpression variable, LocalDefinition local)
        {
            _instructions.EmitStoreLocal(local.Index);
            if (_captured.Contains(variable))
            {
                _instructions.Emit(new BoxLocalInstruction(local.Index));
            }
        }

        private void CompileTryFault(TryExpression expression, bool hasValue)
        {
            var tryStart = _instructions.Count;
            var end = _instructions.MakeLabel();
            var enterTry = new EnterTryFaultInstruction(_instructions.EnsureLabelIndex(end));
            _instructions.Emit(enterTry, continuations: 1);

            PushLabelBlock(LabelScopeKind.Try);
            Compile(expression.Body, asVoid: !hasValue);
            var tryEnd = _instructions.Count;

            // Jump out of the try block to the end of the fault. If we got
            // This far, then the fault block shouldn't be run.
            _instructions.EmitGoto(end, hasValue, hasValue, hasValue);

            // The scope kind used is the same as for finally blocks, which matches the compiled form.
            PushLabelBlock(LabelScopeKind.Finally);
            var startOfFault = _instructions.MakeLabel();
            _instructions.MarkLabel(startOfFault);
            _instructions.Emit(new EnterFaultInstruction(_instructions.EnsureLabelIndex(startOfFault)));
            Compile(expression.Fault!, asVoid: true);
            _instructions.Emit(new LeaveFaultInstruction(), continuations: -1);
            enterTry.SetTryHandler(new TryFaultHandler(tryStart, tryEnd, startOfFault.TargetIndex, _instructions.Count));
            PopLabelBlock();
            PopLabelBlock();
            _instructions.MarkLabel(end);
        }

        // ArrayIndex reads one element of a one-dimensional array.
        private void CompileArrayIndex(BinaryExpression expression)
        {
            Compile(expression.Left, asVoid: false);
            Compile(expression.Right, asVoid: false);
            _instructions.Emit(new ArrayGetInstruction(indexCount: 1));
        }

        // An index without an indexer reads an array element, one index per rank; an indexer runs its getter as a
        // call.
        private void CompileIndex(IndexExpression expression)
        {
            if (expression.Indexer is { } indexer)
            {
                var getter = indexer.GetGetMethod(nonPublic: true) ?? throw Unsupported();
                CompileMethodCall(Expression.Call(expression.Object, getter, expression.Arguments));
                return;
            }
            Compile(expression.Object!, asVoid: false);
            foreach (var argument in expression.Arguments)
            {
                Compile(argument, asVoid: false);
            }
            _instructions.Emit(new ArrayGetInstruction(expression.Arguments.Count));
        }

        // An array of several dimensions is created by its node, which knows the type when the compiler does.
        private void CompileNewArray(NewArrayExpression expression)
        {
            Instruction? rectangular = null;
            if (expression.NodeType == ExpressionType.NewArrayBounds && expression.Expressions.Count != 1)
            {
                rectangular = expression.CreateInstruction() ?? throw Unsupported();
            }
            var elementType = expression.Type.GetElementType()!;
            foreach (var item in expression.Expressions)
            {
                Compile(item, asVoid: false);
            }
            _instructions.Emit(rectangular ?? (expression.NodeType == ExpressionType.NewArrayInit
                ? new NewArrayInitInstruction(elementType, expression.Expressions.Count)
                : new NewArrayBoundsInstruction(elementType)));
        }

        // A decimal operator the factories describe, which the interpreter runs itself, lifted as the node is.
        private bool TryCompileDecimalBinary(BinaryExpression expression)
        {
            if (expression.Method is not DecimalOperatorMethod decimalOperator)
            {
                return false;
            }
            Compile(expression.Left, asVoid: false);
            Compile(expression.Right, asVoid: false);
            _instructions.Emit(new DecimalBinaryInstruction(decimalOperator.Kind, expression.IsLiftedToNull));
            return true;
        }

        private void CompileConvert(UnaryExpression expression)
        {
            if (expression.Method is not null)
            {
                CompileOperatorCall(expression, expression.Method, expression.IsLifted, expression.Operand);
                return;
            }
            if (expression.Type == typeof(void))
            {
                Compile(expression.Operand, asVoid: true);
                return;
            }
            Compile(expression.Operand, asVoid: false);
            CompileConvertToType(
                expression.Operand.Type, expression.Type, expression.NodeType == ExpressionType.ConvertChecked);
        }

        // The value on the stack from one type to another by a built-in conversion.
        private void CompileConvertToType(Type typeFrom, Type typeTo, bool isChecked)
        {
            if (typeFrom == typeTo)
            {
                return;
            }
            // Reference, boxing and unboxing conversions keep the value's representation: widening ones need no
            // check, and narrowing ones (a downcast, an interface cast, unboxing) check the runtime type.
            if (!typeFrom.IsValueType || !typeTo.IsValueType)
            {
                if (!typeTo.IsAssignableFrom(typeFrom))
                {
                    _instructions.Emit(new CastInstruction(typeTo));
                }
                EmitCopyBoxedValue(typeFrom, typeTo);
                return;
            }

            Type nonNullableFrom = typeFrom.GetNonNullableType();
            Type nonNullableTo = typeTo.GetNonNullableType();
            var from = Type.GetTypeCode(nonNullableFrom);
            var to = Type.GetTypeCode(nonNullableTo);
            if (nonNullableFrom == nonNullableTo || from == to && nonNullableTo.IsEnum)
            {
                // The number doesn't change, so an unwrapped nullable is only checked for null, and a wrapped value
                // is already in the form a nullable has.
                if (typeFrom.IsNullable && !typeTo.IsNullable)
                {
                    _instructions.EmitNullableValue();
                    EmitCopyHeldValue(typeTo);
                }
            }
            else if (!nonNullableFrom.IsConvertible() || !nonNullableTo.IsConvertible())
            {
                throw Unsupported();
            }
            else
            {
                // An enum's value converts as its underlying type's, also to that type itself.
                _instructions.EmitNumericConvert(from, to, typeTo.IsNullable, isChecked);
            }
            if (nonNullableTo.IsEnum && nonNullableFrom != nonNullableTo)
            {
                _instructions.Emit(new CastToEnumInstruction(nonNullableTo));
            }
        }

        private void CompileAssign(BinaryExpression expression, bool asVoid)
        {
            // An array element: the array, its indexes, then the value.
            if (expression.Left is IndexExpression { Indexer: null } element)
            {
                Compile(element.Object!, asVoid: false);
                foreach (var argument in element.Arguments)
                {
                    Compile(argument, asVoid: false);
                }
                Compile(expression.Right, asVoid: false);
                _instructions.Emit(new ArraySetInstruction(element.Arguments.Count, preservesValue: !asVoid));
                return;
            }
            if (expression.Left is MemberExpression member)
            {
                CompileMemberAssign(member, expression.Right, asVoid);
                return;
            }
            if (expression.Left is not ParameterExpression target)
            {
                throw Unsupported();
            }
            ValidateValue(target.Type);
            Compile(expression.Right, asVoid: false);
            EmitStoreVariable(target, preservesValue: !asVoid);
            if (!asVoid)
            {
                EmitCopyHeldValue(target.Type);
            }
        }

        // A field, or a property through its setter, of an object or a struct (changed in its box), or static. The
        // receiver is evaluated before the value, as compiled code does.
        private void CompileMemberAssign(MemberExpression member, Expression value, bool asVoid)
        {
            var receiver = member.Expression;
            if (receiver is not null && receiver.Type.IsNullable)
            {
                throw Unsupported();
            }
            ValidateValue(member.Type);
            StructChange? change = null;
            switch (member.Member)
            {
                case FieldInfo field when !field.IsLiteral && !field.IsInitOnly &&
                    field.IsStatic == (receiver is null):
                    if (receiver is not null)
                    {
                        change = CompileChangedReceiver(receiver);
                    }
                    Compile(value, asVoid: false);
                    _instructions.Emit(new StoreFieldInstruction(field, preservesValue: !asVoid));
                    EmitStoreChange(change);
                    if (!asVoid && field.FieldType != member.Type)
                    {
                        // NetWasm: a quoted variable now holds the assigned value's own box.
                        EmitCopyHeldValue(member.Type);
                    }
                    return;
                case PropertyInfo property:
                    var setter = property.GetSetMethod(nonPublic: true);
                    if (setter is not null && setter.IsStatic == (receiver is null) &&
                        setter.GetParameters().Length == 1 &&
                        IsSupportedMethodParameter(setter.GetParameters()[0].ParameterType) &&
                        setter.IsExpressionExecutable)
                    {
                        if (receiver is not null)
                        {
                            change = CompileChangedReceiver(receiver);
                        }
                        Compile(value, asVoid: false);
                        _instructions.Emit(new StorePropertyInstruction(setter, preservesValue: !asVoid));
                        EmitStoreChange(change);
                        return;
                    }
                    break;
            }
            throw Unsupported();
        }

        // New, then each binding on the new object (a struct's in its box): an assignment, a member's own bindings, or a
        // collection member's Add calls.
        private void CompileMemberInit(MemberInitExpression expression)
        {
            CompileNew(expression.NewExpression);
            CompileBindings(expression.Bindings);
        }

        private void CompileBindings(System.Collections.ObjectModel.ReadOnlyCollection<MemberBinding> bindings)
        {
            foreach (var binding in bindings)
            {
                _instructions.Emit(DupInstruction.Instance);
                switch (binding)
                {
                    case MemberAssignment assignment:
                        CompileBindingAssign(assignment);
                        break;
                    case MemberMemberBinding nested:
                        if (nested.Member is PropertyInfo { PropertyType.IsValueType: true })
                        {
                            throw Error.CannotAutoInitializeValueTypeMemberThroughProperty(nested.Member);
                        }
                        var structMember = BeginMemberBinding(nested.Member);
                        CompileBindings(nested.Bindings);
                        EndMemberBinding(structMember);
                        break;
                    case MemberListBinding list:
                        if (list.Member is PropertyInfo { PropertyType.IsValueType: true })
                        {
                            throw Error.CannotAutoInitializeValueTypeElementThroughProperty(list.Member);
                        }
                        var structList = BeginMemberBinding(list.Member);
                        CompileElementInits(list.Initializers);
                        EndMemberBinding(structList);
                        break;
                    default:
                        throw Unsupported();
                }
            }
        }

        // The object is on the stack; the member a nested binding changes replaces it. A struct field's value is a copy in
        // a box of its own, so the object stays under it for the changed copy to be stored back in, by
        // EndMemberBinding with the field this returns; a read-only field's copy is dropped, as compiled code's is.
        private FieldInfo? BeginMemberBinding(MemberInfo member)
        {
            var structField = member is FieldInfo { FieldType.IsValueType: true, IsInitOnly: false } field ? field : null;
            if (structField is not null)
            {
                _instructions.Emit(DupInstruction.Instance);
            }
            CompileMemberRead(member);
            return structField;
        }

        private void EndMemberBinding(FieldInfo? structField)
        {
            if (structField is null)
            {
                _instructions.EmitPop();
            }
            else
            {
                _instructions.Emit(new StoreFieldInstruction(structField, preservesValue: false));
            }
        }

        // The object is on the stack; the binding's member takes the value.
        private void CompileBindingAssign(MemberAssignment assignment)
        {
            switch (assignment.Member)
            {
                case FieldInfo field when !field.IsStatic && !field.IsLiteral && !field.IsInitOnly:
                    Compile(assignment.Expression, asVoid: false);
                    _instructions.Emit(new StoreFieldInstruction(field, preservesValue: false));
                    return;
                case PropertyInfo property when property.GetSetMethod(nonPublic: true) is
                { IsStatic: false, IsExpressionExecutable: true } setter &&
                    setter.GetParameters().Length == 1 &&
                    IsSupportedMethodParameter(setter.GetParameters()[0].ParameterType):
                    Compile(assignment.Expression, asVoid: false);
                    _instructions.Emit(new StorePropertyInstruction(setter, preservesValue: false));
                    return;
            }
            throw Unsupported();
        }

        // The object is on the stack; it is replaced by the member's value.
        private void CompileMemberRead(MemberInfo member)
        {
            switch (member)
            {
                case FieldInfo { IsStatic: false, IsLiteral: false } field:
                    _instructions.EmitLoadField(field);
                    return;
                case PropertyInfo property when property.GetGetMethod(nonPublic: true) is
                { IsStatic: false, IsExpressionExecutable: true } getter && getter.GetParameters().Length == 0:
                    _instructions.EmitCall(getter, argumentCount: 0);
                    return;
            }
            throw Unsupported();
        }

        // New, then the collection's Add for each element.
        private void CompileListInit(ListInitExpression expression)
        {
            CompileNew(expression.NewExpression);
            CompileElementInits(expression.Initializers);
        }

        // The collection is on the stack and stays; each initializer calls its Add method on it.
        private void CompileElementInits(System.Collections.ObjectModel.ReadOnlyCollection<ElementInit> initializers)
        {
            foreach (var initializer in initializers)
            {
                var add = initializer.AddMethod;
                var parameters = add.GetParameters();
                var returnsValue = add.ReturnType != typeof(void);
                if (add.IsStatic || !add.IsExpressionExecutable || parameters.Length != initializer.Arguments.Count ||
                    returnsValue && !ExpressionValidation.IsSupportedInterpreterValue(add.ReturnType))
                {
                    throw Unsupported();
                }
                foreach (var parameter in parameters)
                {
                    if (!IsSupportedMethodParameter(parameter.ParameterType))
                    {
                        throw Unsupported();
                    }
                }
                _instructions.Emit(DupInstruction.Instance);
                foreach (var argument in initializer.Arguments)
                {
                    Compile(argument, asVoid: false);
                }
                _instructions.EmitCall(add, parameters.Length, producesValue: returnsValue);
                if (returnsValue)
                {
                    _instructions.EmitPop();
                }
            }
        }

        private void CompileBlock(BlockExpression expression, bool asVoid)
        {
            var definitions = new LocalDefinition[expression.Variables.Count];
            var definedCount = 0;
            try
            {
                for (var index = 0; index < expression.Variables.Count; index++)
                {
                    var variable = expression.Variables[index];
                    ValidateValue(variable.Type);
                    var definition = _locals.Define(variable);
                    definitions[index] = definition;
                    definedCount++;
                    if (_captured.Contains(variable))
                    {
                        _instructions.Emit(new InitializeBoxedLocalInstruction(
                            definition.Index,
                            GetDefaultValue(variable.Type)));
                    }
                    else
                    {
                        _instructions.EmitInitializeLocal(
                            definition.Index,
                            GetDefaultValue(variable.Type));
                    }
                }

                // A block typed void discards its last expression's value.
                var discardsResult = asVoid || expression.Type == typeof(void);
                for (var index = 0; index < expression.Expressions.Count; index++)
                {
                    Compile(
                        expression.Expressions[index],
                        discardsResult || index != expression.Expressions.Count - 1);
                }
            }
            finally
            {
                for (var index = definedCount - 1; index >= 0; index--)
                {
                    _locals.Undefine(definitions[index]);
                }
            }
        }

        // A nested lambda: compiled on its own, with a closure of the boxes of the variables it captures, into a
        // delegate of the type it names.
        private void CompileLambda(LambdaExpression lambda)
        {
            var closure = ClosureVariableFinder.Free(lambda);
            var interpreter = CompileInterpreter(lambda, closure);
            foreach (var variable in closure)
            {
                EmitLoadBox(variable);
            }
            _instructions.Emit(new CreateDelegateInstruction(lambda, interpreter, closure.Count));
        }

        // A quoted expression is a value; the variables it captures are read through their boxes when it is quoted.
        private void CompileQuote(UnaryExpression quote)
        {
            var captured = ClosureVariableFinder.Free(quote.Operand);
            System.Collections.Generic.Dictionary<ParameterExpression, QuotedVariable>? variables = null;
            if (captured.Count > 0)
            {
                variables = new();
                foreach (var variable in captured)
                {
                    variables.Add(variable, EmitLoadBox(variable));
                    _instructions.EmitPop();
                }
            }
            _instructions.Emit(new QuoteInstruction(quote.Operand, variables));
        }

        private void CompileRuntimeVariables(RuntimeVariablesExpression expression)
        {
            var casts = new CastInstruction[expression.Variables.Count];
            for (var index = 0; index < casts.Length; index++)
            {
                EmitLoadBox(expression.Variables[index]);
                casts[index] = new CastInstruction(expression.Variables[index].Type);
            }
            _instructions.Emit(new NewRuntimeVariablesInstruction(casts));
        }

        // Invoke of a lambda (Expression.Invoke takes no other delegate expression on NetWasm, whose delegate type
        // only the run knows) runs its body in place: the arguments, in order, become its parameters. A label
        // outside the lambda is out of reach, as it is from a lambda compiled on its own.
        private void CompileInvoke(InvocationExpression invocation, bool asVoid)
        {
            var lambda = ClosureVariableFinder.InlinedLambda(invocation);
            if (lambda is null)
            {
                CompileDelegateInvoke(invocation, asVoid);
                return;
            }
            foreach (var argument in invocation.Arguments)
            {
                Compile(argument, asVoid: false);
            }
            CompileInlinedLambda(lambda, asVoid);
        }

        // Invokes the delegate a node gives, by its type's Invoke.
        private void CompileDelegateInvoke(InvocationExpression invocation, bool asVoid)
        {
            if (InvokedDelegates.Find(invocation.Expression.Type) is not { } invoke)
            {
                throw Unsupported();
            }
            CompileMethodCall(Expression.Call(invocation.Expression, invoke, invocation.Arguments));
            if (asVoid && invocation.Type != typeof(void))
            {
                _instructions.EmitPop();
            }
        }

        // Runs a lambda's body in place, its arguments being on the stack.
        private void CompileInlinedLambda(LambdaExpression lambda, bool asVoid)
        {
            var parameters = new LocalDefinition[lambda.Parameters.Count];
            for (var index = 0; index < parameters.Length; index++)
            {
                var parameter = lambda.Parameters[index];
                if (parameter.IsByRef)
                {
                    throw Unsupported();
                }
                ValidateValue(parameter.Type);
                parameters[index] = _locals.Define(parameter);
            }
            var outerLabels = _treeLabels;
            var outerBlock = _labelBlock;
            _treeLabels = new();
            _labelBlock = new LabelScopeInfo(parent: null, LabelScopeKind.Lambda);
            for (var index = parameters.Length - 1; index >= 0; index--)
            {
                _instructions.EmitStoreLocal(parameters[index].Index);
                if (_captured.Contains(lambda.Parameters[index]))
                {
                    _instructions.Emit(new BoxLocalInstruction(parameters[index].Index));
                }
            }
            Compile(lambda.Body, asVoid || lambda.ReturnType == typeof(void));
            ValidateLabels();
            _treeLabels = outerLabels;
            _labelBlock = outerBlock;
            for (var index = parameters.Length - 1; index >= 0; index--)
            {
                _locals.Undefine(parameters[index]);
            }
        }

        private void CompileConditional(
            ConditionalExpression expression,
            bool asVoid)
        {
            if (expression.Test.Type != typeof(bool))
            {
                throw Unsupported();
            }

            // A conditional typed void (IfThen, IfThenElse) discards its branches' values.
            var discardsResult = asVoid || expression.Type == typeof(void);
            var falseLabel = _instructions.MakeLabel();
            var endLabel = _instructions.MakeLabel();
            Compile(expression.Test, asVoid: false);
            _instructions.EmitBranchFalse(falseLabel);
            Compile(expression.IfTrue, discardsResult);
            _instructions.EmitBranch(endLabel, preservesValue: !discardsResult);
            _instructions.MarkLabel(falseLabel);
            Compile(expression.IfFalse, discardsResult);
            _instructions.MarkLabel(endLabel);
        }

        private static void ValidateValue(Type type)
        {
            if (!ExpressionValidation.IsSupportedInterpreterValue(type))
            {
                throw Unsupported();
            }
        }

        private static bool IsSupportedMethodParameter(Type type) =>
            !type.IsByRef &&
            ExpressionValidation.IsSupportedInterpreterValue(type);

        private static object? GetDefaultValue(Type type)
        {
            if (type.IsNullable)
            {
                return null;
            }
            if (!type.IsValueType)
            {
                return null;
            }
            if (type.IsEnum)
            {
                return Enum.ToObject(type, 0);
            }
            return Type.GetTypeCode(type) switch
            {
                TypeCode.Boolean => false,
                TypeCode.Char => '\0',
                TypeCode.SByte => (sbyte)0,
                TypeCode.Byte => (byte)0,
                TypeCode.Int16 => (short)0,
                TypeCode.UInt16 => (ushort)0,
                TypeCode.Int32 => 0,
                TypeCode.UInt32 => 0U,
                TypeCode.Int64 => 0L,
                TypeCode.UInt64 => 0UL,
                TypeCode.Single => 0F,
                TypeCode.Double => 0D,
                TypeCode.Decimal => 0M,
                // Any other value type's default, boxed: the one element of a new one-element array, which the
                // interpreter's array instructions already have the program keep, rather than
                // GetUninitializedObject, which would keep an uninitialized form of every type a program names.
                _ => Array.CreateInstance(type, 1).GetValue(0),
            };
        }

        private static NotSupportedException Unsupported() =>
            new("This expression shape is not executable in the NetWasm profile.");
    }
}
