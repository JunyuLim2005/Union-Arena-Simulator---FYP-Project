using System;
using System.Linq;
using FYP.UA.MatchCore;
using FYP.UA.MatchCore.Tests.Fixtures;
class Program
{
 static UATutorialScenario scenario;
 static PlayerSnapshot Snap => PlayerSnapshotBuilder.Build(scenario.State,new PlayerId(0));
 static void Apply(int seat,MatchCommand command) {
 var s=scenario.State;var r=new MatchCommandProcessor().Process(s,new PlayerId(seat),new MatchCommandEnvelope(s.MatchId,"h-"+s.Revision,s.Revision,command));
 if(!r.Accepted) throw new Exception(command.CommandType+" "+r.Reason);
 scenario.Director.ObserveAcceptedSnapshot(Snap);
 }
 static void Main() {
 int count=0;
 foreach(var type in new[]{typeof(FYP.UA.MatchCore.Tests.UATutorialDirectorTests),typeof(FYP.UA.MatchCore.Tests.UATutorialDeckOrderTests),typeof(FYP.UA.MatchCore.Tests.UATutorialScenarioTests),typeof(FYP.UA.MatchCore.Tests.UATutorialExpansionTests)})
 foreach(var method in type.GetMethods()) {
 var cases=method.GetCustomAttributes(typeof(NUnit.Framework.TestCaseAttribute),false).Cast<NUnit.Framework.TestCaseAttribute>().ToArray();
 if(cases.Length>0) foreach(var c in cases) {method.Invoke(Activator.CreateInstance(type),c.Arguments);count++;}
 else if(method.GetCustomAttributes(typeof(NUnit.Framework.TestAttribute),false).Length>0){method.Invoke(Activator.CreateInstance(type),null);count++;}
 }
 Console.WriteLine("Reflected all tutorial tests: "+count+" passed");
 var tests=new FYP.UA.MatchCore.Tests.UATutorialExpansionTests();
 tests.LessonSelectionExposesCatalogAndDeterministicScenarioFactory();
 tests.CatalogContainsTheFullCourseEightBasicsAndTwoAdvancedLessons();
 tests.EveryLessonHasAStableStartingPointAndPreservesAllCardInstances();
 tests.ApLessonCompletesOnlyAfterAnAcceptedEnergyPlay();
 tests.RaidCompletesOnlyAfterRealStackAndPositionChoice(false);
 tests.RaidCompletesOnlyAfterRealStackAndPositionChoice(true);
 tests.ChallengeAllowsAlternativesAndCompletesOnlyAfterAuthoritativeVictory();
 tests.ChallengeLossOffersRetryWithoutCompletion();
 Console.WriteLine("All direct expansion test calls passed");
 foreach(var info in UATutorialLessons.All) {scenario=UATutorialScenario.Create("check",EvaRedFixture.CreateDeck(),info.Lesson);Console.WriteLine(info.Lesson+" "+scenario.Director.CurrentStep);}
 foreach(bool move in new[]{false,true}) {
 scenario=UATutorialScenario.Create("raid",EvaRedFixture.CreateDeck(),UATutorialLesson.Raid);
 var p=scenario.State.Player(0);Apply(0,new RaidCommand(p.Hand.First(c=>c.Definition.CardId==UATutorialDeckOrder.Eva080).TopInstanceId,p.EnergyLine.First(c=>c.Definition.CardId==UATutorialDeckOrder.Eva069).TopInstanceId));
 Console.WriteLine("Raid pending "+scenario.Director.CurrentStep);
 var session=Snap.PendingEffectSession;Apply(0,new ChooseOptionCommand(session.Id,session.Candidates[move?1:0].Token));Console.WriteLine("Raid result "+scenario.Director.CurrentStep);
 }
 scenario=UATutorialScenario.Create("win",EvaRedFixture.CreateDeck(),UATutorialLesson.Challenge);Apply(0,new SelectPhaseCommand(UAPhase.Attack));
 foreach(var attacker in scenario.State.Player(0).FrontLine.Select(c=>c.TopInstanceId).ToArray()) {
 Apply(0,new DeclareAttackCommand(attacker));
 if(Snap.PendingEffectSession!=null){var se=Snap.PendingEffectSession;Apply(0,new SelectLifeCardsCommand(se.Id,new[]{se.Candidates[0].Token}));}
 for(int i=0;i<30;i++){var command=new UATutorialOpponent().NextCommand(scenario.State,scenario.Director.CurrentStep);if(command==null)break;Apply(1,command);}
 Console.WriteLine("Challenge "+scenario.State.Outcome+" "+scenario.Director.CurrentStep);
 if(scenario.State.Outcome!=MatchOutcome.InProgress)break;
 }
 }
}
