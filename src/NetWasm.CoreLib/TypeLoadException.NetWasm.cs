// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/coreclr/nativeaot/System.Private.CoreLib/src/System/TypeLoadException.NativeAot.cs
// NetWasm: the runtime part, Native AOT's (no runtime type or assembly loader).

namespace System
{
    public partial class TypeLoadException
    {
        private void SetMessageField()
        {
            _message ??= SR.Arg_TypeLoadException;
        }
    }
}
