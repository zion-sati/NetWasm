// Copied from dotnet/performance src/benchmarks/micro/runtime/perflab/LowLevelPerf.cs at
// ceb046992aa203f881d7c8a29d50a105805ecb42: NewDelegateClassEmptyInstanceFn and NewDelegateClassEmptyStaticFn drop
// every delegate they create, so desktop .NET and NetWasm skip the allocation and time an empty loop, and Mono AOT's
// LLVM deletes the loop. Here each delegate is stored in a slot of a static array that the next 63 do not overwrite,
// so every runtime creates and keeps each one. The originals stay, marked in mono-removed.txt.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using BenchmarkDotNet.Attributes;
using MicroBenchmarks;

namespace PerfLabTests
{
    [BenchmarkCategory(Categories.Runtime, Categories.Perflab)]
    public class LowLevelPerfKept
    {
        public static int InnerIterationCount = 100000;

        public static Class aClassFiled;
        public static MyDelegate[] kept = new MyDelegate[64];

        [GlobalSetup(Target = nameof(NewDelegateClassEmptyInstanceFn))]
        public void SetupNewDelegateClassEmptyInstanceFn() => aClassFiled = new Class();

        [Benchmark]
        public void NewDelegateClassEmptyInstanceFn()
        {
            Class aClass = aClassFiled;
            MyDelegate[] slots = kept;

            for (int i = 0; i < InnerIterationCount; i++)
                slots[i & 63] = new MyDelegate(aClass.EmptyInstanceFunction);
        }

        [Benchmark]
        public void NewDelegateClassEmptyStaticFn()
        {
            MyDelegate[] slots = kept;

            for (int i = 0; i < InnerIterationCount; i++)
                slots[i & 63] = new MyDelegate(Class.EmptyStaticFunction);
        }
    }
}
