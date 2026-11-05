using System.Reflection;
using System.Runtime.Loader;

string project = Directory.GetCurrentDirectory();
string compiled = Path.Combine(project, "Temp", "bin", "Debug");
string[] dependencies = new[]
{
    compiled,
    Path.Combine(project, "Library", "ScriptAssemblies"),
    Path.Combine(project, "Library", "PackageCache", "com.unity.ext.nunit@d8c07649098d", "net40", "unity-custom"),
    @"D:\Unity\6000.3.9f1\Editor\Data\Managed",
    @"D:\Unity\6000.3.9f1\Editor\Data\Managed\UnityEngine"
};
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    string? path = dependencies.Select(directory => Path.Combine(directory, name.Name + ".dll"))
        .FirstOrDefault(File.Exists);
    return path == null ? null : AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
};

var targets = new Dictionary<string, string[]>
{
    ["FYP.UA.MatchCore.Tests"] = new[]
    {
        "FYP.UA.MatchCore.Tests.UATutorialDirectorTests",
        "FYP.UA.MatchCore.Tests.UATutorialScenarioTests",
        "FYP.UA.MatchCore.Tests.UATutorialDeckOrderTests"
    },
    ["FYP.UA.Networking.Tests"] = new[]
    {
        "FYP.UA.Networking.Tests.UATutorialMatchHostTests"
    }
};
var hostMethods = new HashSet<string>
{
    "DrawTriggerWaitsForBothPlayerConfirmationsAndResultContinue",
    "PlayerTriggerAndOpponentCompleteTheRealSessionFlow",
    "TickRestoresPlayerInteractionAfterPresentationBecomesReady",
    "TickReassertsPauseWhenPresentationRestoresInteraction"
};
int passed = 0;
int failed = 0;
foreach (var target in targets)
{
    Assembly assembly = Assembly.LoadFrom(Path.Combine(compiled, target.Key + ".dll"));
    foreach (string typeName in target.Value)
    {
        Type type = assembly.GetType(typeName, throwOnError: true)!;
        foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (target.Key == "FYP.UA.Networking.Tests" && !hostMethods.Contains(method.Name)) continue;
            object[] attributes = method.GetCustomAttributes(inherit: true).ToArray();
            var arguments = attributes.Where(attribute => attribute.GetType().FullName == "NUnit.Framework.TestCaseAttribute")
                .Select(attribute => (object[])attribute.GetType().GetProperty("Arguments")!.GetValue(attribute)!).ToList();
            if (arguments.Count == 0 && attributes.Any(attribute => attribute.GetType().FullName == "NUnit.Framework.TestAttribute"))
                arguments.Add(Array.Empty<object>());
            foreach (object[] values in arguments)
            {
                string label = type.Name + "." + method.Name + "(" + string.Join(",", values) + ")";
                try
                {
                    object instance = Activator.CreateInstance(type)!;
                    method.Invoke(instance, values);
                    Console.WriteLine("PASS " + label);
                    passed++;
                }
                catch (Exception error)
                {
                    while (error is TargetInvocationException && error.InnerException != null) error = error.InnerException;
                    Console.WriteLine("FAIL " + label + Environment.NewLine + error);
                    failed++;
                }
            }
        }
    }
}
Console.WriteLine($"Managed Tutorial checks passed={passed} failed={failed}");
return failed == 0 ? 0 : 1;
