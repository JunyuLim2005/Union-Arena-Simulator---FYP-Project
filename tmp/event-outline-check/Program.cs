using System;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests;
using NUnit.Framework;

int failures = 0;
int passed = 0;
foreach (MethodInfo method in typeof(MainActionAvailabilityTests).GetMethods())
{
    TestCaseAttribute[] cases = method.GetCustomAttributes<TestCaseAttribute>().ToArray();
    object[][] arguments = cases.Length > 0
        ? cases.Select(item => item.Arguments).ToArray()
        : method.IsDefined(typeof(TestAttribute))
            ? new[] { Array.Empty<object>() }
            : Array.Empty<object[]>();
    foreach (object[] values in arguments)
    {
        try
        {
            method.Invoke(new MainActionAvailabilityTests(), values);
            passed++;
            Console.WriteLine("PASS " + method.Name + "(" + string.Join(",", values) + ")");
        }
        catch (Exception exception)
        {
            failures++;
            Console.WriteLine("FAIL " + method.Name + ": " + (exception.InnerException ?? exception));
        }
    }
}
Console.WriteLine($"MainActionAvailability: passed={passed}, failed={failures}");
return failures == 0 ? 0 : 1;
