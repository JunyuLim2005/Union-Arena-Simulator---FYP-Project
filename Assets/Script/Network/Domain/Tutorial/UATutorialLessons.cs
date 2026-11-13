using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace FYP.UA.MatchCore
{
    public enum UATutorialLesson
    {
        FullBasics, CardBasics, TurnPhases, ApAndEnergy, OpponentTurn,
        Movement, MainAndAttack, Trigger, BlockAndBP, Raid, Challenge
    }

    public sealed class UATutorialLessonInfo
    {
        public UATutorialLessonInfo(UATutorialLesson lesson, string title, string description, string group)
        { Lesson = lesson; Title = title; Description = description; Group = group; }
        public UATutorialLesson Lesson { get; }
        public string Title { get; }
        public string Description { get; }
        public string Group { get; }
    }

    public static class UATutorialLessons
    {
        public static IReadOnlyList<UATutorialLessonInfo> All { get; } = new ReadOnlyCollection<UATutorialLessonInfo>(new[]
        {
            Info(UATutorialLesson.FullBasics, "Full Basics", "Play the complete eight-lesson guided course.", "Course"),
            Info(UATutorialLesson.CardBasics, "Card Basics", "Read a card and explore the board.", "Basics"),
            Info(UATutorialLesson.TurnPhases, "Turn Phases", "Learn the order of a turn.", "Basics"),
            Info(UATutorialLesson.ApAndEnergy, "AP and Energy", "Play a character to your Energy Line.", "Basics"),
            Info(UATutorialLesson.OpponentTurn, "Opponent Turn", "Observe your opponent prepare their field.", "Basics"),
            Info(UATutorialLesson.Movement, "Movement", "Move a character to your Front Line.", "Basics"),
            Info(UATutorialLesson.MainAndAttack, "Main and Attack", "Build energy and deal your first damage.", "Basics"),
            Info(UATutorialLesson.Trigger, "Trigger", "Reveal Life and activate a Draw Trigger.", "Basics"),
            Info(UATutorialLesson.BlockAndBP, "Block and BP", "Block an attack and compare BP.", "Basics"),
            Info(UATutorialLesson.Raid, "Raid", "Raid onto Rei, choose a position, and resolve the stack.", "Advanced"),
            Info(UATutorialLesson.Challenge, "Victory Challenge", "Choose your own plays and win a real battle.", "Advanced")
        });
        private static UATutorialLessonInfo Info(UATutorialLesson lesson, string title, string description, string group) =>
            new UATutorialLessonInfo(lesson, title, description, group);
        public static UATutorialLessonInfo Get(UATutorialLesson lesson)
        {
            foreach (var info in All) if (info.Lesson == lesson) return info;
            throw new ArgumentOutOfRangeException(nameof(lesson));
        }
    }
}
