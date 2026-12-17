// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Validator reads a type's properties from the table the compiler builds (ValidatedPropertyTable): the attributes of
// each property that carries a ValidationAttribute or DisplayAttribute, a getter case for each one that carries a
// ValidationAttribute, and the other properties' names and types where TryValidateProperty or ValidateProperty is
// reached. The fixture runs that code against desktop: TryValidateObject with all properties and with Required alone,
// ValidateObject, a type whose only attribute is a DisplayAttribute, TryValidateProperty and ValidateProperty by name
// on attributed, display-only, unattributed and unknown members and with values of the wrong type, inherited
// properties, a ValidationAttribute of the program's own that reads its context, a struct, and a generic type's
// instances. Each case returns a hash of the results, messages, member and display names it saw, and of the
// parameter name of each ArgumentException.
public sealed class ValidatedPropertyTableSemanticsTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ValidatorReadsTheCompilersPropertyTableAsDesktopReadsReflection(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ValidatedPropertyTables",
            "NetWasm.Correctness.ValidatedPropertyTables",
            Source,
            [.. Enumerable.Range(0, 9)])
        {
            Optimization = optimization,
            // RangeAttribute's messages format objects, which reaches DateTimeOffset's and the local time zone's.
            PlatformWorld = true,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;

        namespace NetWasm.Correctness.ValidatedPropertyTables;

        public sealed class Order
        {
            [Required]
            [Display(Name = "Customer name")]
            public string? Customer { get; set; }

            [Range(1, 100)]
            public int Quantity { get; set; }

            [StringLength(8, MinimumLength = 2)]
            public string Code { get; set; } = "ab";

            [Display(Name = "Shown label")]
            public string? Label { get; set; }

            public string Notes { get; set; } = "";

            public int Count { get; set; }
        }

        public sealed class Shown
        {
            [Display(Name = "Full name")]
            public string? Name { get; set; }

            public int Age { get; set; }
        }

        public class Person
        {
            [Required]
            public string? First { get; set; }

            [Range(0, 150)]
            public int Age { get; set; }
        }

        public sealed class Employee : Person
        {
            [Required]
            [MinLength(2)]
            public string? Badge { get; set; }

            public int Desk { get; set; }
        }

        [AttributeUsage(AttributeTargets.Property)]
        public sealed class EvenAttribute : ValidationAttribute
        {
            public int Offset { get; set; }

            protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
                value is int number && (number + Offset) % 2 == 0
                    ? ValidationResult.Success
                    : new ValidationResult("odd " + context.DisplayName + " " + value, new[] { context.MemberName! });
        }

        public sealed class Counts
        {
            [Even(Offset = 1)]
            public int Odd { get; set; } = 3;

            [Even]
            [Display(Name = "Pair count")]
            public int Pairs { get; set; } = 5;

            public long Big { get; set; }
        }

        public struct Point
        {
            [Range(0, 10)]
            public int X { get; set; }

            [Required]
            public string? Tag { get; set; }
        }

        public sealed class Box<T>
        {
            [Required]
            public T? Value { get; set; }
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input) => input switch
            {
                0 => AllProperties(),
                1 => RequiredOnly(),
                2 => DisplayOnly(),
                3 => PropertiesByName(),
                4 => Inherited(),
                5 => OwnAttribute(),
                6 => Throwing(),
                7 => Struct(),
                _ => Generic(),
            };

            private static int AllProperties()
            {
                var hash = ObjectResults(17, new Order { Quantity = 0, Code = "x" }, true);
                hash = ObjectResults(hash, new Order { Customer = "c", Quantity = 100, Code = "abcdefgh" }, true);
                return ObjectResults(hash, new Order { Customer = "", Quantity = 101, Code = "abcdefghi", Count = -1 }, true);
            }

            private static int RequiredOnly()
            {
                var hash = ObjectResults(19, new Order { Quantity = 0, Code = "x" }, false);
                return ObjectResults(hash, new Order { Customer = "c", Quantity = 0, Code = "x" }, false);
            }

            private static int DisplayOnly()
            {
                var hash = Hash(23, new ValidationContext(new Shown()) { MemberName = "Name" }.DisplayName);
                hash = Hash(hash, new ValidationContext(new Shown()) { MemberName = "Age" }.DisplayName);
                hash = Hash(hash, new ValidationContext(new Order()) { MemberName = "Label" }.DisplayName);
                hash = Hash(hash, new ValidationContext(new Order()) { MemberName = "Notes" }.DisplayName);
                hash = ObjectResults(hash, new Shown { Age = -5 }, true);
                hash = PropertyResults(hash, new Shown(), "Name", "x");
                hash = PropertyResults(hash, new Shown(), "Name", 5);
                hash = PropertyResults(hash, new Shown(), "Age", 5);
                return PropertyResults(hash, new Shown(), "Age", "x");
            }

            private static int PropertiesByName()
            {
                var order = new Order();
                var hash = PropertyResults(29, order, "Notes", "n");
                hash = PropertyResults(hash, order, "Notes", 5);
                hash = PropertyResults(hash, order, "Notes", null);
                hash = PropertyResults(hash, order, "Count", 3);
                hash = PropertyResults(hash, order, "Count", null);
                hash = PropertyResults(hash, order, "Nope", "x");
                hash = PropertyResults(hash, order, "Customer", null);
                hash = PropertyResults(hash, order, "Customer", "c");
                hash = PropertyResults(hash, order, "Quantity", "x");
                hash = PropertyResults(hash, order, "Quantity", 500);
                hash = PropertyResults(hash, order, "Label", null);
                hash = PropertyResults(hash, order, "Label", 7);
                hash = Thrown(hash, () => Validator.ValidateProperty(null, new ValidationContext(order) { MemberName = "Customer" }));
                return Thrown(hash, () => Validator.ValidateProperty(4L, new ValidationContext(order) { MemberName = "Count" }));
            }

            private static int Inherited()
            {
                var hash = ObjectResults(31, new Employee { Age = 200, Badge = "b" }, true);
                hash = ObjectResults(hash, new Employee { First = "f", Badge = "bb" }, true);
                Person person = new Employee();
                hash = ObjectResults(hash, person, true);
                hash = ObjectResults(hash, new Person { Age = -1 }, true);
                hash = PropertyResults(hash, new Employee(), "First", null);
                hash = PropertyResults(hash, new Employee(), "Desk", 3);
                return PropertyResults(hash, new Employee(), "Desk", "x");
            }

            private static int OwnAttribute()
            {
                var hash = ObjectResults(37, new Counts(), true);
                hash = ObjectResults(hash, new Counts { Odd = 4, Pairs = 6 }, true);
                hash = PropertyResults(hash, new Counts(), "Pairs", 9);
                hash = PropertyResults(hash, new Counts(), "Big", 5L);
                return PropertyResults(hash, new Counts(), "Big", 5);
            }

            private static int Throwing()
            {
                var empty = new Order();
                var hash = Thrown(41, () => Validator.ValidateObject(empty, new ValidationContext(empty), true));
                var partial = new Order { Customer = "c" };
                hash = Thrown(hash, () => Validator.ValidateObject(partial, new ValidationContext(partial), true));
                hash = Thrown(hash, () => Validator.ValidateObject(partial, new ValidationContext(empty), true));
                var valid = new Order { Customer = "c", Quantity = 1 };
                return Thrown(hash, () => Validator.ValidateObject(valid, new ValidationContext(valid), true));
            }

            private static int Struct()
            {
                var hash = ObjectResults(43, new Point { X = 11 }, true);
                hash = ObjectResults(hash, new Point { X = 10, Tag = "t" }, true);
                hash = PropertyResults(hash, new Point(), "X", -1);
                return PropertyResults(hash, new Point(), "Tag", 1);
            }

            private static int Generic()
            {
                var hash = ObjectResults(47, new Box<string>(), true);
                hash = ObjectResults(hash, new Box<string> { Value = "v" }, true);
                hash = ObjectResults(hash, new Box<int>(), true);
                hash = PropertyResults(hash, new Box<int>(), "Value", null);
                return PropertyResults(hash, new Box<string>(), "Value", 3);
            }

            private static int ObjectResults(int hash, object instance, bool allProperties)
            {
                var results = new List<ValidationResult>();
                try
                {
                    var valid = Validator.TryValidateObject(instance, new ValidationContext(instance), results, allProperties);
                    return Results(Mix(hash, valid ? 1 : 2), results);
                }
                catch (Exception exception)
                {
                    return Failure(hash, exception);
                }
            }

            private static int PropertyResults(int hash, object instance, string member, object? value)
            {
                var results = new List<ValidationResult>();
                try
                {
                    var context = new ValidationContext(instance) { MemberName = member };
                    var valid = Validator.TryValidateProperty(value, context, results);
                    return Results(Mix(hash, valid ? 3 : 4), results);
                }
                catch (Exception exception)
                {
                    return Failure(hash, exception);
                }
            }

            private static int Thrown(int hash, Action action)
            {
                try
                {
                    action();
                    return Mix(hash, 5);
                }
                catch (ValidationException exception)
                {
                    hash = Mix(Hash(hash, exception.Message), exception.ValidationAttribute switch
                    {
                        RequiredAttribute => 6,
                        RangeAttribute => 7,
                        null => 8,
                        _ => 9,
                    });
                    return Results(hash, new[] { exception.ValidationResult });
                }
                catch (Exception exception)
                {
                    return Failure(hash, exception);
                }
            }

            private static int Failure(int hash, Exception exception) => exception switch
            {
                ArgumentNullException argument => Hash(Mix(hash, 10), argument.ParamName),
                ArgumentException argument => Hash(Mix(hash, 11), argument.ParamName),
                _ => Mix(hash, 12),
            };

            private static int Results(int hash, IEnumerable<ValidationResult> results)
            {
                foreach (var result in results)
                {
                    hash = Hash(hash, result.ErrorMessage);
                    foreach (var member in result.MemberNames)
                    {
                        hash = Hash(hash, member);
                    }
                    hash = Mix(hash, 13);
                }
                return hash;
            }

            private static int Hash(int hash, string? text)
            {
                if (text is null)
                {
                    return Mix(hash, -1);
                }
                hash = Mix(hash, text.Length);
                foreach (var character in text)
                {
                    hash = Mix(hash, character);
                }
                return hash;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);
        }
        """;
}
