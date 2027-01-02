// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Reflection;

namespace System.Linq.Expressions
{
    // An array type's Get method, which the runtime makes rather than any assembly: one int per rank, and the element.
    // C# reads an element of a rectangular array in an expression tree by calling it.
    internal sealed class ArrayGetMethod : SelfRunningMethod
    {
        private readonly Type _arrayType;
        private readonly ParameterInfo[] _parameters;

        internal ArrayGetMethod(Type arrayType)
        {
            IsUsed = true;
            _arrayType = arrayType;
            _parameters = new ParameterInfo[arrayType.GetArrayRank()];
            for (var index = 0; index < _parameters.Length; index++)
            {
                _parameters[index] = new IndexParameter(this, index);
            }
        }

        // Whether the program has made one: a constant in a program that never does, which so keeps no code for them.
        internal static bool IsUsed { get; private set; }

        public override string Name => "Get";

        public override Type DeclaringType => _arrayType;

        public override Type ReflectedType => _arrayType;

        public override Type ReturnType => _arrayType.GetElementType()!;

        public override MethodAttributes Attributes => MethodAttributes.Public;

        public override CallingConventions CallingConvention => CallingConventions.Standard | CallingConventions.HasThis;

        public override ParameterInfo[] GetParameters() => (ParameterInfo[])_parameters.Clone();

        // The runtime has one Get for each array type.
        public override bool Equals(object? obj) => obj is ArrayGetMethod other && other._arrayType == _arrayType;

        public override int GetHashCode() => _arrayType.GetHashCode();

        public override string ToString()
        {
            var element = ReturnType;
            var text = (element.IsPrimitive ? element.Name : element.ToString()) + " Get(Int32";
            for (var index = 1; index < _parameters.Length; index++)
            {
                text += ", Int32";
            }
            return text + ")";
        }

        internal override object? Run(object? receiver, object?[]? arguments)
        {
            var indexes = new int[_parameters.Length];
            for (var index = 0; index < indexes.Length; index++)
            {
                indexes[index] = (int)arguments![index]!;
            }
            return ((Array)receiver!).GetValue(indexes);
        }

        private sealed class IndexParameter : ParameterInfo
        {
            internal IndexParameter(MemberInfo member, int position)
            {
                ClassImpl = typeof(int);
                MemberImpl = member;
                PositionImpl = position;
            }
        }
    }
}
