// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Runtime.Intrinsics;

namespace System.Runtime.CompilerServices
{
    internal static partial class ArrayLoops
    {
        private static TLane Extreme<TLane>(ref TLane data, int count, bool maximum)
            where TLane : unmanaged, IBinaryInteger<TLane>
        {
            var result = data;
            var index = 1;
            if (count >= Vector128<TLane>.Count)
            {
                var extreme = Vector128.LoadUnsafe(ref data);
                for (index = Vector128<TLane>.Count; index <= count - Vector128<TLane>.Count; index += Vector128<TLane>.Count)
                {
                    var value = Vector128.LoadUnsafe(ref data, (nuint)index);
                    extreme = maximum ? Vector128.Max(extreme, value) : Vector128.Min(extreme, value);
                }
                result = extreme.ToScalar();
                for (var lane = 1; lane < Vector128<TLane>.Count; lane++)
                {
                    var value = extreme.GetElement(lane);
                    result = maximum ? TLane.Max(result, value) : TLane.Min(result, value);
                }
            }
            for (; index < count; index++)
            {
                var value = Unsafe.Add(ref data, index);
                result = maximum ? TLane.Max(result, value) : TLane.Min(result, value);
            }
            return result;
        }
    }
}
