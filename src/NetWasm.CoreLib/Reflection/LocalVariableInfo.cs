// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Reflection/LocalVariableInfo.cs

using System.Diagnostics;

namespace System.Reflection
{
    public class LocalVariableInfo
    {
        public virtual Type LocalType { get { Debug.Fail("type must be set!"); return null!; } }
        public virtual int LocalIndex => 0;
        public virtual bool IsPinned => false;
        protected LocalVariableInfo() { }
        public override string ToString() => IsPinned ?
            $"{LocalType} ({LocalIndex}) (pinned)" :
            $"{LocalType} ({LocalIndex})";
    }
}
