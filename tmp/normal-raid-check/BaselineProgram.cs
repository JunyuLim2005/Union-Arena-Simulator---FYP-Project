using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework.Api;
using NUnit.Framework.Internal;

var runner = new NUnitTestAssemblyRunner(new DefaultTestAssemblyBuilder());
runner.Load(Assembly.GetExecutingAssembly(), new Dictionary<string, object>());
var result = runner.Run(TestListener.NULL, new NUnit.Framework.Internal.Filters.FullNameFilter("FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.SearchMakesTheSelectedCharacterPubliclyRevealed"));
System.IO.File.WriteAllText("tmp/normal-raid-check/baseline-093.xml", result.ToXml(true).OuterXml);
Console.WriteLine($"Domain NUnit: total={(result.PassCount + result.FailCount + result.SkipCount)}, passed={result.PassCount}, failed={result.FailCount}, skipped={result.SkipCount}");
return result.FailCount == 0 ? 0 : 1;


